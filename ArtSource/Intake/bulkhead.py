"""C-07 guard light, dimensions in metres. Use with Blender --background --factory-startup
--python-exit-code 1 -P ArtSource/Intake/bulkhead.py [-- --review PATH --qa QA_SCRIPTS].
"""
from pathlib import Path
from math import sin, cos, pi, tau
from mathutils import Vector
import bpy, bmesh, sys, json

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
out = Path(__file__).resolve().parents[2] / 'Assets/_Project/Resources/C07Intake'
out.mkdir(parents=True, exist_ok=True)
coats = dict(cast='383738', reflector='8e7051', cage='5a5145', bolt='bbb4a1', lens='ffb457')
parts = {k: bmesh.new() for k in coats}

def loft(name, sections):
    bm=parts[name]
    rows=[[bm.verts.new((-x,-z,y)) for x,y,z in ring] for ring in sections]
    faces=[bm.faces.new(rows[0]),bm.faces.new(rows[-1])]
    for a,b in zip(rows,rows[1:]):
        for n in range(len(a)):
            faces.append(bm.faces.new([a[n-1],a[n],b[n],b[n-1]]))
    bmesh.ops.recalc_face_normals(bm,faces=faces)

def case(name,profile,span):
    rings=[]
    for x,r in profile:
        ring=[]
        for s in (1,-1):
            for i in range(15):
                t=i*pi/14
                ring.append((x,s*r*cos(t),s*(span+r*sin(t))))
        rings.append(ring)
    loft(name,rings)

def tube(name,points,r,segments=10):
    pts=[Vector(p) for p in points]
    rings=[]
    for i,p in enumerate(pts):
        tangent=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        u=tangent.cross(Vector((0,0,1)) if abs(tangent.z)<.8 else Vector((0,1,0))).normalized()
        v=tangent.cross(u)
        rings.append([p+(u*cos(t*tau/segments)+v*sin(t*tau/segments))*r for t in range(segments)])
    loft(name,rings)

# The compressed gasket and the stamped bezel surround the opal glass.
case('cast',[(0,.106),(.007,.113),(.053,.113),(.065,.108),(.078,.097)],.194)
case('reflector',[(.077,.096),(.082,.102),(.096,.101),(.102,.095)],.185)
case('cast',[(.101,.088),(.106,.087),(.109,.082)],.178)
case('lens',[(.108,.075),(.128,.071),(.144,.059),(.156,.034),(.16,.012)],.177)
for s in (-1,1):
    z=s*.272
    tube('reflector',[(.067,0,z),(.096,0,z)],.026,20)
    tube('bolt',[(.094,0,z),(.113,0,z)],.016,6)
    tube('cast',[(.041,0,s*.282),(.041,0,s*.343)],.041,8)
    tube('reflector',[(.041,0,s*.322),(.041,0,s*.337)],.043,12)
    tube('bolt',[(.041,0,s*.34),(.041,0,s*.352)],.034,8)
for z in (-.191,-.097,0,.097,.191):
    points=[(.085,.089,z)]
    for i in range(15):
        t=i*pi/14
        points.append((.105+.072*sin(t),.089*cos(t),z))
    points.append((.085,-.089,z))
    tube('cage',points,.0048,8)
for y in (-.028,.028):
    tube('cage',[(.172,y,-.194),(.172,y,.194)],.004,8)

for k,bm in parts.items():
    bm.normal_update()
    for e in bm.edges:
        assert e.is_manifold and e.is_contiguous
        e.smooth=e.calc_face_angle()<.88
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
    bm.normal_update()
    uv=bm.loops.layers.uv.new('metres')
    for f in bm.faces:
        assert f.calc_area()>1e-10
        f.smooth=True
        axis=max(range(3),key=lambda i:abs(f.normal[i]))
        for loop in f.loops:
            x,z,y=loop.vert.co
            loop[uv].uv=Vector(((-z,y),(-x,y),(-x,-z))[axis])*2
    mesh=bpy.data.meshes.new(k)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    ob=bpy.data.objects.new(k,mesh)
    scene.collection.objects.link(ob)
    mat=bpy.data.materials.new(k)
    mat.diffuse_color=(*[(c/255)**2.2 for c in bytes.fromhex(coats[k])],1)
    mesh.materials.append(mat)

bpy.ops.export_scene.fbx(filepath=str(out/'Bulkhead.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
    apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_space_transform=True,bake_space_transform=True,
    mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False)

if '--review' in sys.argv and '--qa' in sys.argv:
    folder=Path(sys.argv[sys.argv.index('--review')+1])
    folder.mkdir(parents=True, exist_ok=True)
    sys.path.insert(0,sys.argv[sys.argv.index('--qa')+1])
    import qa_check, review_shots
    names=list(parts)
    # This fixture mounts to a vertical wall. Present the wide face to the QA camera.
    for ob in scene.objects:
        ob.rotation_euler.z=pi/2
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=False)
    report=qa_check.run(objects=names,profile='game',eps=.0001,tol=.002)
    (folder/'check.json').write_text(json.dumps(report,ensure_ascii=False,indent=1,default=str))
    for mode in ['random','wire']:
        review_shots.run(objects=names,mode=mode,res=490,out=str(folder/(mode+'.png')),views=['front','top'])
