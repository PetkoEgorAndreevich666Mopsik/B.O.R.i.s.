"""57/02. Blender --background --factory-startup --python-exit-code 1
-P ArtSource/Workstations/pendant.py [-- --review DIR --qa QA_SCRIPTS].
Dimensions below in millimetres. Each moving assembly has its own pivot.
"""
from math import hypot, pi, sin, cos, tau
from pathlib import Path
from mathutils import Vector
import bpy, bmesh, json, sys

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
out = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/C07Workstations'
coats = dict(shell='e4a42a', diffuser='fff0ce', trim='74462a', neck='986232',
             socket='866047', guide='c39051', hub='604431', braid='b59460',
             handle='bf7d39', ferrule='dca55b', band='60311d')
arm = hypot(1080, 680)
pivots = {
    'shell': (0,2855,0), 'trim': (0,2855,0), 'neck': (0,2855,0), 'diffuser': (0,2855,0),
    'socket': (0,3700,0), 'guide': (0,3700,0), 'hub': (0,3700,0),
    'braid': (0,3190,arm), 'handle': (0,1680,arm), 'ferrule': (0,1680,arm), 'band': (0,1680,arm)
}
parts = {k: bmesh.new() for k in coats}
uvs = {k: bm.loops.layers.uv.new('Turned') for k,bm in parts.items()}
island = {k:0 for k in parts}
counts = {'trim':8, 'guide':5, 'hub':8}


def turn(name, rows, n=32, centre=(0,0,0), axis='y', rope=False):
    """Spin (height, radius) pairs, arc length UVs. Join poles, split UV at the seam."""
    bm, uv = parts[name], uvs[name]
    closed = rows[0] == rows[-1]
    assert closed or rows[0][1] == rows[-1][1] == 0
    distance = [0]
    for (y,r),(h,q) in zip(rows, rows[1:]):
        distance.append(distance[-1] + hypot(y-h, r-q))
    def point(x,y,z):
        if axis == 'z': y,z = -z,y
        elif axis == 'x': x,y = y,-x
        x,y,z = Vector((x,y,z)) + Vector(centre)
        return bm.verts.new((-.001*x,-.001*z,.001*y))
    rings = []
    for j,(height,radius) in enumerate(rows):
        if not radius: rings.append([point(0,height,0)]*n)
        elif closed and j == len(rows)-1: rings.append(rings[0])
        else:
            row = []
            for k in range(n):
                a = tau*k/n
                if rope:
                    a += tau*height/37
                    r = radius * (1-.086*cos(tau*3*k/n))
                else: r = radius
                row.append(point(r*cos(a),height,r*sin(a)))
            rings.append(row)
    offset = island[name]
    island[name]+=1
    rows_in_uv = counts.get(name,1)
    faces=[]
    for j,(lo,hi) in enumerate(zip(rings,rings[1:])):
        v0,v1 = [(offset+d/distance[-1])/rows_in_uv for d in distance[j:j+2]]
        for k in range(n):
            l=(k+1)%n
            corners = {lo[k]:(k/n,v0),hi[k]:(k/n,v1),hi[l]:((k+1)/n,v1),lo[l]:((k+1)/n,v0)}
            face = bm.faces.new(list(corners))
            faces.append(face)
            for loop in face.loops: loop[uv].uv = corners[loop.vert]
    bm.normal_update()
    if sum(f.normal.dot(f.calc_center_median())*f.calc_area() for f in faces)<0:
        bmesh.ops.reverse_faces(bm,faces=faces)


# Deep drawn steel shade, continuous rolled edge and a separate frosted insert.
turn('shell',[(0,371),(-3,373),(-3.6,377),(-2,380),(2,382),(7,382),(12,380),
              (15,375),(16,367),(23,362),(49,354),(81,342),(110,327),(139,307),
              (167,284),(193,257),(214,230),(233,198),(249,165),(260,128),(265,101),
              (267,86),(273,79),(276,72),(276,56),(265,55),(249,110),(234,155),
              (208,211),(166,270),(108,316),(49,344),(12,354),(3,359),(0,371)],96)
turn('trim',[(-5,370),(-4,377),(-1,380),(1,380),(2,377),(-1,368),(-6,359),
             (-6,342),(0,341),(4,348),(5,365),(-5,370)],96)
turn('diffuser',[(-19,0),(-18,116),(-15,222),(-10,302),(-6,327),(-2,344),(3,349),
                 (11,347),(16,334),(18,0)],96)
turn('neck',[(266,0),(266,78),(269,86),(275,87),(280,84),(283,73),(286,69),
             (298,65),(343,65),(351,62),(360,52),(366,42),(368,31),(378,30),
             (383,34),(390,34),(394,31),(394,0)],48)
turn('trim',[(308,61),(308,67),(311,68),(317,68),(319,67),(319,61),(308,61)],48)
for i in range(6):
    a=tau*i/6
    turn('trim',[(279,0),(279,4.8),(285,4.6),(286,3.7),(286,0)],8,(77*cos(a),0,77*sin(a)))
# One ceiling rose. Bronze tube and locknuts all share this datum.
turn('socket',[(-112,0),(-112,29),(-101,31),(-98,36),(-95,38),(-72,38),(-61,41),
               (-52,54),(-41,83),(-34,109),(-27,115),(-13,116),(-11,122),
               (-4,123),(1,120),(1,0)],64)
turn('hub',[(-462,0),(-462,17),(-454,19),(-93,19),(-93,0)],24)
for i in range(4):
    a=tau*i/4 + pi/4
    turn('hub',[(-45,0),(-45,5),(-43,7),(-31,7),(-31,0)],8,(99*cos(a),0,99*sin(a)))
for y in (-446,-143):
    turn('guide',[(y,0),(y,22),(y+4,26),(y+12,26),(y+14,22),(y+14,0)],24)
# Rigid hollow arm. The pull exits tangentially over a grooved bronze roller.
turn('guide',[(1,0),(1,12),(84,12),(86,10),(arm-42,10),(arm-39,13),(arm-26,13),
              (arm-26,0)],24,(0,-463,0),'z')
turn('hub',[(30,0),(30,19),(78,19),(84,17),(84,0)],12,(0,-463,0),'z')
roller = (0,-463,arm-23)
turn('guide',[(-14,0),(-14,24),(-12,29),(-8,29),(-6,26),(-4,19),(4,19),
              (6,26),(8,29),(12,29),(14,24),(14,0)],36,roller,'x')
turn('hub',[(-19,0),(-19,8),(-16,11),(16,11),(19,8),(19,0)],8,roller,'x')
turn('guide',[(-514,5),(-514,11),(-511,13),(-493,13),(-489,11),(-489,5),(-514,5)],
     24,(0,0,arm))
turn('hub',[(-500,0),(-500,5),(-475,5),(-475,0)],12,(0,0,arm-10))
turn('braid',[(-1466,0)]+[(-1466+1470*i/410,4.4) for i in range(411)]+[(4,0)],12,rope=True)
# Finger recess and narrow dark inlay on the turned pearwood grip.
turn('handle',[(-66,0),(-65,13),(-61,20),(-55,26),(-46,30),(-36,31),(-27,30),
               (-18,27),(-4,21),(8,18),(15,17),(25,17),(31,19),(35,22),(39,22),
               (42,20),(43,17),(46,16),(46,0)],40)
turn('band',[(-38,30),(-38,31.2),(-37,31.6),(-32,31.6),(-31,31.1),
             (-31,30),(-38,30)],40)
turn('ferrule',[(42,0),(42,17),(44,18),(49,18),(54,15),(56,10),(64,9),(66,7),(66,0)],32)

for name,bm in parts.items():
    assert island[name]==counts.get(name,1),(name,island[name])
    bm.normal_update()
    for edge in bm.edges:
        assert edge.is_manifold and edge.is_contiguous, name
        edge.smooth = edge.calc_face_angle() < (.98 if name=='braid' else .72)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
    bm.normal_update()
    for f in bm.faces:
        assert f.calc_area()>1.e-10, (name,f.calc_area())
        f.smooth=True
    mesh=bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    ob=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(ob)
    mat=bpy.data.materials.new(name)
    mat.diffuse_color=tuple((v/255)**2.2 for v in bytes.fromhex(coats[name]))+(1,)
    mesh.materials.append(mat)
    print(name,len(mesh.polygons),'triangles')

target = out/'Enamel57.fbx'
bpy.ops.export_scene.fbx(filepath=str(target),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
   apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_space_transform=True,bake_space_transform=True,
   mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False)

if '--review' in sys.argv:
    folder=Path(sys.argv[sys.argv.index('--review')+1])
    folder.mkdir(parents=True,exist_ok=True)
    sys.path.insert(0,sys.argv[sys.argv.index('--qa')+1])
    import qa_check, review_shots
    names=list(parts)
    for ob in scene.objects:
        x,y,z = pivots[ob.name]
        ob.location = (-x*.001,-z*.001,y*.001)
    bpy.context.view_layer.update()
    report=qa_check.run(objects=names,profile='game',eps=.00008,tol=.002)
    (folder/'check.json').write_text(json.dumps(report,ensure_ascii=False,indent=1,default=str))
    for mode in ['random','wire']:
        review_shots.run(objects=names,mode=mode,res=570,out=str(folder/(mode+'.png')),views=['right','front'])
    def dims(o):
        bounds=[o.matrix_world @ Vector(v) for v in o.bound_box]
        return Vector([max(row)-min(row) for row in zip(*bounds)])
    original={o.name:(dims(o),len(o.data.polygons)) for o in scene.objects}
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(target))
    after=bpy.context.scene.objects
    assert set(after.keys())==set(original)
    for ob in after:
        expected,tris=original[ob.name]
        assert (dims(ob)-expected).length<.0001 and len(ob.data.polygons)==tris,(ob.name,expected,dims(ob),tris,len(ob.data.polygons))
        assert ob.location.length<.0001 and ob.data.uv_layers.active
    print('Reimport verified',len(after),'meshes')
