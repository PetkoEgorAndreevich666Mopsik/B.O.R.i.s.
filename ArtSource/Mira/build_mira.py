"""Build Mira's articulated fit model. Blender 5.x in a fresh background process.

blender -b --factory-startup -P ArtSource/Mira/build_mira.py
Dimensions below are in mm, expressed in Unity coordinates (front = -Z).
One mesh per moving assembly. The .blend keeps local pivots, the FBX has
the same pivots as flat nodes, ready to be re-parented without axis offsets.
"""
import math
import sys
from pathlib import Path
from math import sin, cos, pi, radians
import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
if '--' in sys.argv:
    ROOT = Path(sys.argv[sys.argv.index('--') + 1])
SOURCE = ROOT / "ArtSource/Mira/MiraFit.blend"
EXPORT = ROOT / "Assets/_Project/Art/Models/MiraFit.fbx"

# Flat study colours only, for assessing shapes and reach in the room.
SWATCH = dict(Enamel='F9D79F', Rim='FFE8BE', Lagoon='167D72', Deep='104F4C',
              Amber='FFB112', Rubber='292C31', Axle='837763', Glass='10202B',
              Eye='52F5FB', Wire='F29D12', Alloy='BFB194', Board='657641',
              Pocket='243E39', Fold='B78651', Red='DF4C36', Sea='205F74')
MATS = {}
PIVOTS = {}
PARENTS = {}
PARTS = {}
active = None
if not bpy.app.background:
    raise RuntimeError('Use a new Blender background process.')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
group = bpy.data.collections.new('Mira | service study')
scene.collection.children.link(group)
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1


def point(v):
    x, y, z = v
    return Vector((-x, -z, y)) * .001


def linear(v):
    return ((int(v, 16) / 255 + .055) / 1.055) ** 2.4


for key, hexval in SWATCH.items():
    mat = MATS[key] = bpy.data.materials.new('Mira_' + key)
    mat.diffuse_color = (*[linear(hexval[k:k+2]) for k in (0, 2, 4)], 1.)
    if not mat.node_tree:
        mat.use_nodes = True
    bs = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Base Color'].default_value = mat.diffuse_color
    bs.inputs['Roughness'].default_value = .26 if key == 'Glass' else .52
    if key == 'Eye':
        bs.inputs['Emission Color'].default_value = mat.diffuse_color
        bs.inputs['Emission Strength'].default_value = 1.3


def part(name, pivot=(0, 0, 0), parent='Hull'):
    global active
    active = name
    PIVOTS[name] = point(pivot)
    PARENTS[name] = parent
    PARTS[name] = []


def shape(verts, faces, color, bevel=0):
    data = bpy.data.meshes.new(active)
    data.from_pydata([point(p) for p in verts], [], faces)
    data.materials.append(MATS[color])
    data.update()
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        edges = [e for e in bm.edges if e.calc_face_angle(0) > .48]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel*.001, segments=3, clamp_overlap=True,
                        profile=.5, affect='EDGES')
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for face in bm.faces:
        face.smooth = True
    for edge in bm.edges:
        edge.smooth = edge.calc_face_angle(0) < .9
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.to_mesh(data)
    bm.free()
    data.update()
    PARTS[active].append(data)


def sweep(rings, color, bevel=0, closed=False):
    n, m = len(rings[0]), len(rings)
    faces = []
    for j in range(m if closed else m-1):
        for i in range(n):
            k, a, b = (i+1) % n, j*n, ((j+1) % m)*n
            faces.append([a+i, a+k, b+k, b+i])
    if not closed:
        faces.extend([list(range(n)), list(range(n*(m-1), n*m))])
    shape([q for ring in rings for q in ring], faces, color, bevel)


def outline(poly, z0, z1, color, bevel=0):
    sweep([[(x, y, z) for x, y in poly] for z in (z0, z1)], color, bevel)


def rect(x, y, w, h, r=0, n=6):
    if not r:
        return [(x+w*i/2, y+h*j/2) for i, j in ((1,1),(-1,1),(-1,-1),(1,-1))]
    return [(x+i*(w*.5-r)+r*cos((a+k/n)*pi*.5), y+j*(h*.5-r)+r*sin((a+k/n)*pi*.5))
            for a, (i,j) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))) for k in range(n+1)]


def box(p, size, color, bevel=0, radius=0):
    x,y,z = p
    w,h,d = size
    outline(rect(x,y,w,h,radius),z-d/2,z+d/2,color,bevel)


def cyl(p, axis, radius, length, color, bevel=0, n=24):
    c, axis = Vector(p), Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    sweep([[c+axis*t+(u*cos(i*2*pi/n)+v*sin(i*2*pi/n))*radius for i in range(n)]
           for t in (-length/2,length/2)], color, bevel)


def rod(a,b,r,color,bevel=0,n=14):
    v, w = Vector(a), Vector(b)
    cyl((v+w)*.5,w-v,r,(w-v).length,color,bevel,n)


def curve(points, r, color, n=10):
    pts = list(map(Vector, points))
    axis = (pts[1]-pts[0]).normalized()
    u = axis.orthogonal().normalized()
    rings = []
    for i,p in enumerate(pts):
        tangent = (pts[min(i+1,len(pts)-1)] - pts[max(0,i-1)]).normalized()
        u = axis.rotation_difference(tangent) @ u
        axis, v = tangent, tangent.cross(u)
        rings.append([p+r*(u*cos(k*2*pi/n)+v*sin(k*2*pi/n)) for k in range(n)])
    sweep(rings,color)


def arc(a,b,c,count=8):
    return [Vector(a)*(1-t)**2+Vector(b)*(2*t*(1-t))+Vector(c)*t*t for t in (i/count for i in range(count+1))]


X,Y,Z = (1,0,0),(0,1,0),(0,0,1)
# Both shells share the exact same curved hatch template, with a reveal.
TOP, FRONT = 765, -228
def rim(z, grow=0, height=440, width=1, top=TOP):
    right = [(0,0),(116,0)]
    right += arc((116,0),(150,0),(159,36),8)[1:]
    right += [(257,392)]
    right += arc((257,392),(268,440),(214,440),8)[1:]
    return [(s*x*(width+grow/240),top+grow-y*(height+2*grow)/440,z)
            for s,poly in ((1,right),(-1,list(reversed(right[1:])))) for x,y in poly]


def outer(z,w,h,top):
    # Round shoulders and a heavier base, fitted around a real cavity.
    a = [(0,0),(207,0)]
    a += arc((207,0),(280,0),(304,110))[1:]
    a += [(362,506)]
    a += arc((362,506),(380,610),(285,610))[1:]
    return [(s*x*w/366,top-y*h/610,z)
            for s,poly in ((1,a),(-1,list(reversed(a[1:])))) for x,y in poly]


part('Hull',parent=None)
sweep([rim(-22,7),rim(-204,7),rim(-222,7),rim(FRONT,12),
       outer(FRONT,317,555,882),outer(-220,339,580,896),outer(-194,356,602,906),
       outer(-137,365,615,911),outer(110,365,615,911),outer(170,356,604,906),
       outer(202,337,586,895),outer(216,309,552,878)],'Enamel')
# Replace the cavity's end cap visually with a dark liner and the service shelf.
sweep([rim(-25,4),rim(-31,4)],'Pocket')
sweep([rim(-29,6),rim(-223,6),rim(-224,3),rim(-29,3)],'Deep',closed=True)
for s in [-1,1]:
    box((s*181,610,224),(121,315,57),'Rubber',10,48)
    box((s*181,610,250),(91,262,12),'Axle',3,37)
for i in range(4):
    box((0,557+i*32,217),(120,17,7),'Rubber',2,7)
# Rounded plinth, wheel guards and rear castor.
def deck(levels,color):
    sweep([[(x,y,z) for x,z in rect(0,0,w,d,r,9)] for y,w,d,r in levels],color)
deck([(50,570,360,112),(67,619,398,125),(132,622,428,129)],'Rubber')
deck([(87,611,465,106),(106,650,514,124),(132,668,550,140),
      (242,699,554,143),(294,736,512,142),(307,728,482,135),(319,698,444,126)],'Lagoon')
for s in (-1,1):
    part('Wheel'+('L' if s>0 else 'R'),(s*370,167,0))
    cyl((s*370,167,0),X,167,116,'Rubber',18,40)
    cyl((s*428,167,0),X,103,12,'Enamel',5,32)
    cyl((s*434,167,0),X,53,9,'Axle',3)
    cyl((s*439,167,0),X,25,7,'Rubber',2)
    active='Hull'
    cyl((s*317,167,0),X,64,96,'Axle',5)
    sweep([[(s*x,167+r*cos(a),r*sin(a)) for x,r in ((295,179),(429,179),(429,207),(295,207))]
           for a in [radians(-83+166*i/30) for i in range(31)]],'Lagoon',5)
cyl((0,69,211),X,69,69,'Rubber',10)
for s in (-1,1):
    cyl((s*36,69,211),X,26,13,'Alloy',2)
    box((s*38,116,209),(12,96,47),'Axle',4)
# Hazard marks are silhouette/identity cues. No weathering or textures on the study.
for x,w in [(-180,49),(-81,56),(21,52)]:
    outline([(x-29,137),(x+w-29,137),(x+w+29,221),(x+29,221)],-280,-272,'Amber',1)
for x,y,w,h in [(127,182,9,76),(164,182,9,76),(145,145,35,9),(145,219,35,9),(202,219,43,9)]:
    box((x,y,-276),(w,h,7),'Rim',1)
outline([(187,141),(197,141),(224,216),(213,216)],-279,-272,'Rim',1)
# Head on a short bearing. Tilt is a pose, not a deformation of the face.
cyl((0,916,0),Y,198,53,'Lagoon',9,48)
cyl((0,945,0),Y,163,21,'Rubber',5,40)
part('Head',(0,944,0))
cyl((0,957,0),Y,111,85,'Axle',8,36)
def face(z,w,h,shift=0):
    return [(x,y+16*(1-(x/(w*.5))**2),z) for x,y in rect(0,1044+shift,w,h,h*.49,12)]
sweep([face(z,w,h) for z,w,h in [(-172,376,193),(-160,412,222),(-128,443,234),
      (-70,451,240),(25,448,235),(88,397,195),(125,318,138),(140,198,78)]],'Enamel')
sweep([face(z,w,h) for z,w,h in [(-191,321,151),(-188,346,166),(-181,366,182),(-165,374,187)]],'Glass')
for s in (-1,1):
    sweep([[(s*72+rx*cos(i*pi/16),1059+ry*sin(i*pi/16),z) for i in range(32)]
           for z,rx,ry in [(-197,28,43),(-194,32,47),(-187,33,48)]],'Eye')

# Detachable panel with four axis-matched fasteners and a filter on the reverse.
part('Cover',(0,545,FRONT))
sweep([rim(-253,-9),rim(-250,-3),rim(-244),rim(-231),rim(-228,-4)],'Enamel')
box((0,737,-253),(145,39,10),'Axle',3,16)
box((0,739,-258),(125,25,6),'Rubber',2,11)
for s in (-1,1):
    box((s*96,746,-222),(25,18,17),'Alloy',3)
box((0,699,-223),(74,27,11),'Deep',3,12)
box((0,522,-223),(263,312,16),'Rubber',4,22)
for i,(x,y) in enumerate([(-170,555),(170,555),(-200,395),(200,395)]):
    active='Hull'
    cyl((x,y,-124),Z,16,194,'Alloy',2)
    cyl((x,y,-221),Z,10,5,'Rubber',1)
    part('Bolt'+str(i),(x,y,-253),'Cover')
    cyl((x,y,-254),Z,26,13,'Rubber',3)
    cyl((x,y,-261),Z,21,4,'Axle',1)
    outline([(x-16,y-10),(x-11,y-15),(x+16,y+10),(x+11,y+15)],-265,-261,'Glass')
part('Filter',(0,522,-207),'Cover')
box((0,522,-210),(248,298,13),'Fold',3,16)
for i in range(12):
    x = -104.5 + i*19
    box((x,522,-202),(17,269,11),'Alloy',5)
for s in (-1,1):
    box((s*85,383,-201),(39,31,16),'Lagoon',3)
# Fan cartridge, thin duct and interchangeable left/right controllers.
active='Hull'
box((0,568,-83),(88,285,114),'Deep',5)
box((0,632,-144),(80,80,25),'Rubber',4)
cyl((0,632,-158),Z,12,8,'Axle',2)
for i in range(6):
    outline([(x*cos(i*pi/3)-y*sin(i*pi/3),632+x*sin(i*pi/3)+y*cos(i*pi/3))
             for x,y in [(6,0),(19,12),(34,7),(32,-6),(10,-5)]],-161,-155,'Board',1)
part('Duct',(0,568,-165))
outline([(-43,706),(43,706),(34,641),(33,496),(44,425),(-44,425),(-33,496),(-34,641)],-177,-163,'Lagoon',4)
box((0,689,-178),(66,22,7),'Pocket',2,10)
for s,key in ((1,'L'),(-1,'R')):
    active='Hull'
    x = s*96
    box((x,559,-42),(95,262,24),'Pocket',5)
    for side in (-1,1):
        box((x+side*47.6,559,-93),(6,226,67),'Board',2)
    box((x,559,-58),(54,39,11),'Axle',3)
    for dx in [-15,-5,5,15]:
        for dy in [-8,8]:
            cyl((x+dx,559+dy,-65),Z,3,4,'Amber',.4,10)
    cyl((150*s,635,-97),Z,9,137,'Rubber',2)
    part('Controller'+key,(x,559,-113))
    box((x,559,-111),(88,248,86),'Board',6,12)
    box((x,645,-154),(54,46,5),'Deep',1)
    for n in range(5):
        box((x,466+22*n,-157),(72,14,11),'Alloy',4)
    box((x,442,-156),(41,27,10),'Lagoon',3)
    part('Plug'+key,(x,645,-167))
    box((x,645,-166),(44,40,18),'Enamel',4)
    box((x,669,-167),(27,16,15),'Lagoon',2)
    part('Lead'+key,(x,645,-167))
    curve(arc((x,637,-168),(x,568,-169),(150*s,607,-167),12)[:-1]+
          [Vector((150*s,607,-167)),Vector((150*s,635,-160))],6,'Wire')
# Sailboat badge on a fixed clear patch above Mira's left arm.
active='Hull'
box((208,822,-227),(116,116,13),'Rim',3,12)
box((208,822,-234),(105,105,4),'Sea',1,8)
for col,poly in [('Rim',[(168,810),(200,810),(200,853)]),
                 ('Amber',[(215,810),(245,810),(215,854)]),
                 ('Wire',[(167,805),(247,805),(229,788),(185,788)]),
                 ('Red',[(210,863),(228,859),(210,854)])]:
    outline(poly,-238,-235,col)
box((207,833,-236),(4,58,4),'Rim')
curve([(168+i*5,781+2*sin(i*1.15),-236) for i in range(17)],2,'Eye',6)

# Arms are authored straight. Pose by rotating the bearing, elbow and wrist;
# no length changes are needed even with a parcel between the two grippers.
for s,key in ((1,'L'),(-1,'R')):
    p = 377*s
    active='Hull'
    cyl((s*302,770,0),X,117,87,'Rubber',6,32)
    part('Shoulder'+key,(p,770,0))
    cyl((s*357,770,0),X,147,83,'Lagoon',10,40)
    cyl((s*400,770,0),X,134,13,'Deep',3,40)
    cyl((s*407,770,0),X,71,23,'Axle',6,32)
    cyl((s*419,770,0),X,44,8,'Rubber',2)
    part('Jumper'+key,(s*409,770,0),'Shoulder'+key)
    curve([(s*412,770+87*sin(a),87*cos(a)) for a in [radians(-8-i*7) for i in range(27)]],8,'Amber')
    for sign in (-1,1):
        box((s*414,770,88*sign),(24,34,32),'Enamel' if sign<0 else 'Rubber',3)
    box((s*415,683,0),(25,25,29),'Lagoon',4)
    part('Cap'+key,(s*423,770,0),'Shoulder'+key)
    # Recess behind the disc clears the service loop. Amber bands turn with it.
    sweep([[(s*x,770+r*sin(a),r*cos(a)) for x,r in [(394,148),(427,146),(451,136),
            (469,98),(475,66),(475,53),(441,53),(433,128),(394,134)]]
            for a in [radians(-57+294*k/44) for k in range(45)]],'Lagoon')
    cyl((s*458,770,0),X,72,32,'Lagoon',3,40)
    cyl((s*464,770,0),X,55,38,'Rubber',4)
    cyl((s*483,770,0),X,40,10,'Axle',3)
    cyl((s*488,770,0),X,19,6,'Rubber',1)
    for angle in [82,136]:
        sweep([[(s*x,770+r*sin(a+d),r*cos(a+d)) for x,r,d in
                [(399,150,0),(426,148,.21),(446,140,.36),(446,133,.36),(426,142,.21),(399,144,0)]]
               for a in [radians(angle+i*4) for i in range(10)]],'Amber')
    part('Upper'+key,(p,770,0),'Shoulder'+key)
    box((p,554,0),(56,208,76),'Enamel',9)
    box((p,544,-37),(23,121,9),'Axle',3,8)
    part('Lower'+key,(p,450,0),'Upper'+key)
    box((p,327.5,0),(66,226,65),'Enamel',8)
    box((p,325,-33),(38,164,11),'Lagoon',3,10)
    box((p,325,-39),(17,104,5),'Pocket',2,6)
    cyl((p,450,0),Z,52,86,'Rubber',5)
    for sign in [-1,1]:
        cyl((p,450,44*sign),Z,37,9,'Axle',2)
        cyl((p,450,49*sign),Z,14,6,'Rubber',1)
    part('Hand'+key,(p,205,0),'Lower'+key)
    cyl((p,205,0),Z,39,72,'Rubber',4)
    cyl((p,205,-37),Z,23,9,'Axle',3)
    for finger in [-1,1]:
        part(('Inner' if finger<0 else 'Outer')+key,(p+finger*s*20,193,0),'Hand'+key)
        def jaw(profile, color):
            width = {'Enamel':25, 'Amber':27, 'Rubber':23}[color]
            outline([(p+finger*s*u,205-v) for u,v in profile],-width,width,color,2)
        jaw([(3,21),(32,6),(59,42),(62,72),(29,77),(24,52)],'Enamel')
        jaw([(28,66),(62,62),(60,96),(39,130),(14,145),(5,121),(26,92)],'Amber')
        jaw([(26,75),(36,79),(28,103),(9,123),(3,115),(18,90)],'Rubber')

# Join only the rigid sub-pieces. The functional parts and their origins stay separate.
objects = {}
for name, meshes in PARTS.items():
    bm = bmesh.new()
    materials = []
    for mesh in meshes:
        mat = mesh.materials[0]
        if mat not in materials:
            materials.append(mat)
        for f in mesh.polygons:
            f.material_index = materials.index(mat)
        bm.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)
    bmesh.ops.translate(bm, verts=list(bm.verts), vec=-PIVOTS[name])
    data = bpy.data.meshes.new(name)
    for mat in materials:
        data.materials.append(mat)
    bm.to_mesh(data)
    bm.free()
    data.update()
    obj = objects[name] = bpy.data.objects.new(name, data)
    group.objects.link(obj)
    obj.location = PIVOTS[name]
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    mod = obj.modifiers.new('Surface normals','WEIGHTED_NORMAL')
    mod.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.context.view_layer.update()
EXPORT.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.export_scene.fbx(filepath=str(EXPORT), object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_space_transform=True, mesh_smooth_type='FACE', bake_anim=False,
                         add_leaf_bones=False, path_mode='AUTO')
for name, obj in objects.items():
    parent = PARENTS[name]
    if parent:
        obj.parent = objects[parent]
        obj.location = PIVOTS[name] - PIVOTS[parent]
    obj.select_set(False)
for sign,side in [(1,'L'),(-1,'R')]:
    objects['Upper'+side].rotation_euler.y = radians(sign*25)
    objects['Lower'+side].rotation_euler.y = radians(-sign*20)
    objects['Hand'+side].rotation_euler.y = radians(-sign*5)
objects['Head'].rotation_euler.y = radians(-7)
bpy.context.view_layer.update()
for area in bpy.context.screen.areas if bpy.context.screen else ():
    if area.type == 'VIEW_3D':
        view = area.spaces.active
        view.region_3d.view_location = (0,0,.59)
        view.region_3d.view_rotation = Vector((.18,-1,-.16)).to_track_quat('-Z','Y')
        view.region_3d.view_distance = 2.25
        view.shading.color_type = 'MATERIAL'
        view.overlay.show_overlays = False
SOURCE.parent.mkdir(parents=True,exist_ok=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE))
print('Mira study:', len(objects), 'assemblies')

