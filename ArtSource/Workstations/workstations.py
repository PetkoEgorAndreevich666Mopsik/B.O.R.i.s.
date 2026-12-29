"""Furniture for C-07, metres / Y up. Blender 5.3, no extensions required.
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Workstations/workstations.py
Append -- --review DIRECTORY for a Cycles contact sheet and optional --qa PATH
to the installed blender-asset-qa/scripts directory. No exports depend on it.
"""
from math import sin, cos, pi, tau
from pathlib import Path
import random
import runpy
import sys
import bpy
import bmesh
from mathutils import Vector as V, Matrix

repo = Path(__file__).resolve().parents[2]
out = repo / 'Assets/_Project/Resources/C07Workstations'
out.mkdir(parents=True, exist_ok=True)
review = Path(sys.argv[sys.argv.index('--review') + 1]) if '--review' in sys.argv else None
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
I = Matrix.Identity(3)
O, X, Y, Z = [V(t) for t in ((0,0,0),(1,0,0),(0,1,0),(0,0,1))]
P = {}                    # per-material BMeshes within each rigid assembly
assemblies = {}
rng = random.Random(72)
coats = dict(oak='a28768',dark='5c4835',rim='9c7957',rubber='38383a',
             iron='545357',cast='363739',nickel='b9b2a3',black='252321',
             oxide='ab4029',bone='ddceac',green='365449',glass='778888',ink='315772',opal='fff5d2')
coats.update(brass='bf9155',pad='33483e',slate='425a63',alloy='878684',linen='d3c2a2')
coats.update(paper='dbbb87',felt='625653')
mats = {}

def convert(p):
    # Unity mirrors X when reading FBX. Match the harbour model export convention.
    x, y, z = p
    return (-x, -z, y)

def rot(deg, axis='Y'):
    return Matrix.Rotation(deg*pi/180,3,axis)

def radial(t):
    return X*sin(t) - Z*cos(t)

def mesh(color, rings, edge=0, loop=False, seg=1):
    bm = P.setdefault(color, None)
    if bm is None:
        bm = P[color] = bmesh.new()
    rv = [[bm.verts.new(convert(v)) for v in row] for row in rings]
    faces = [] if loop else [bm.faces.new(rv[0]), bm.faces.new(rv[-1])]
    for i in range(len(rv) if loop else len(rv)-1):
        a, b = rv[i], rv[(i+1)%len(rv)]
        for j in range(len(a)):
            faces.append(bm.faces.new([a[j-1],a[j],b[j],b[j-1]]))
    bmesh.ops.recalc_face_normals(bm,faces=faces)
    if edge:
        edges = [e for e in {e for f in faces for e in f.edges} if e.calc_face_angle() > .49]
        bmesh.ops.bevel(bm, geom=edges, offset=edge, segments=seg, affect='EDGES', clamp_overlap=True)

def box(m, p, dims, bevel=0, rotation=I, seg=1):
    w,h,d = [v*.5 for v in dims]
    mesh(m,[[V(p)+rotation@V((a,b,c)) for a,b in ((-w,-h),(w,-h),(w,h),(-w,h))]
            for c in (-d,d)],bevel,seg=seg)

def spin(m, p, axis, path, n=24, loop=False):
    forward = V(axis).normalized()
    u = forward.cross(Z if abs(forward.z)<.8 else Y).normalized()
    v = forward.cross(u)
    mesh(m,[[V(p)+forward*h+(u*cos(t*tau/n)+v*sin(t*tau/n))*radius
            for t in range(n)] for h,radius in path], loop=loop)

def rod(m, a, b, r, n=10, r2=None):
    spin(m,a,V(b)-V(a),[(0,r),((V(b)-V(a)).length,r if r2 is None else r2)],n)

def fastener(p, axis=-Z, r=.012):
    p = V(p)
    if r>=.027:
        spin('black',p,axis,[(0,1.55*r),(.22*r,1.55*r),(.27*r,1.47*r)],24)
        spin('nickel',p,axis,[(.24*r,r),(.84*r,r),(.91*r,.93*r)],6)
    else:
        rod('black',p,p+axis*r*.27,r*1.55,12)
        rod('nickel',p+axis*r*.24,p+axis*r*.91,r,6)

def cable(m, points, r, n=7, loop=False):
    pts = [V(p) for p in points]
    rings = []
    for i,p in enumerate(pts):
        a = pts[i-1] if i or loop else p
        b = pts[(i+1)%len(pts)] if i<len(pts)-1 or loop else p
        w = (b-a).normalized()
        u = w.cross((X if abs(w.x)<.9 else Y) if not rings else v).normalized()
        v = u.cross(w)
        rings.append([p + (u*cos(j*tau/n)+v*sin(j*tau/n))*r for j in range(n)])
    mesh(m,rings,loop=loop)

def hoop(m, p, u, v, radius, thickness, n=32):
    cable(m,[V(p)+radius*(u*cos(i*tau/n)+v*sin(i*tau/n)) for i in range(n)],thickness,8,True)

def beam(m,a,b,w,h,edge=.002):
    d = V(b)-V(a)
    box(m,(V(a)+V(b))*.5,(w,h,d.length),edge,Z.rotation_difference(d.normalized()).to_matrix())

def finish(label):
    batches=[]
    for m,bm in P.items():
        bm.normal_update()
        for e in bm.edges:
            assert e.is_manifold and e.is_contiguous, (label,m,'open')
            e.smooth = e.calc_face_angle() < 0.64
        bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY')
        bm.normal_update()
        uv = bm.loops.layers.uv.new('metres')
        for f in bm.faces:
            assert f.calc_area()>1e-10, (label,m,'face area',f.calc_area())
            f.smooth = True
            axis = max(range(3),key=lambda i: abs(f.normal[i]))
            for loop in f.loops:
                x,z,y=loop.vert.co
                coord = ((-z,y),(-x,y),(-x,-z))[axis]
                loop[uv].uv = V(coord)*(.62 if m in ('oak','dark','rim') else 1.87)
        name = label+'_'+m
        data = bpy.data.meshes.new(name)
        bm.to_mesh(data)
        bm.free()
        data.update()
        assert not data.validate(verbose=True), name
        if m not in mats:
            mat = bpy.data.materials.new(m)
            mat.diffuse_color = (*[(c/255)**2.2 for c in bytes.fromhex(coats[m])],1)
            mat.metallic = dict(nickel=.69,cast=.42,iron=.48,green=.25,alloy=.47,brass=.63).get(m,.04)
            mat.roughness = dict(nickel=.34,green=.33,rubber=.74).get(m,.46)
            if not mat.node_tree:
                mat.use_nodes = True
            shader = next(k for k in mat.node_tree.nodes if k.type=='BSDF_PRINCIPLED')
            shader.inputs['Base Color'].default_value=mat.diffuse_color
            shader.inputs['Metallic'].default_value=mat.metallic
            shader.inputs['Roughness'].default_value=mat.roughness
            if m=='glass':
                shader.inputs['Alpha'].default_value=.13
                shader.inputs['Roughness'].default_value=.12
            if m=='opal':
                shader.inputs['Emission Color'].default_value=(1,.79,.55,1)
                shader.inputs['Emission Strength'].default_value=2.2
            if m in ('oak','dark','rim'):
                img=mat.node_tree.nodes.new('ShaderNodeTexImage')
                img.image=bpy.data.images.load(str(out.parent/'C07Surfaces/OakColor.jpg'),check_existing=True)
                mixer=mat.node_tree.nodes.new('ShaderNodeMixRGB')
                mixer.blend_type='MULTIPLY'
                mixer.inputs[0].default_value=1
                mixer.inputs[1].default_value=dict(oak=(.58,.72,.78,1),dark=(.104,.16,.216,1),rim=(.72,.8,.83,1))[m]
                mat.node_tree.links.new(img.outputs[0],mixer.inputs[2])
                mat.node_tree.links.new(mixer.outputs[0],shader.inputs['Base Color'])
            mats[m]=mat
        data.materials.append(mats[m])
        ob=bpy.data.objects.new(name,data)
        scene.collection.objects.link(ob)
        batches.append(ob)
    P.clear()
    assemblies[label]=batches
    print(label,sum(len(o.data.polygons) for o in batches),'triangles,',len(batches),'batches')

def central():
    # 1101 mm is shared with the functional surface in the prototype.
    spin('dark',O,Y,[(.961,1.727),(.968,1.746),(.981,1.755),(1.078,1.755),(1.094,1.751),(1.101,1.742)],160)
    spin('cast',O,Y,[(.925,1.644),(.934,1.676),(.951,1.687),(.963,1.687)],128)
    # Raised black binding and a thin burnished line, not a moving turntable.
    spin('rubber',O,Y,[(1.097,.917),(1.102,.917),(1.103,.912)],128)
    spin('black',O,Y,[(1.100,.908),(1.104,.911),(1.108,.916),(1.108,.945),(1.101,.951)],128,True)
    spin('nickel',O,Y,[(1.106,.922),(1.109,.925),(1.109,.935),(1.106,.938)],128,True)
    spin('nickel',O,Y,[(.013,.69),(.021,.707),(.066,.707),(.073,.698),(.073,.54),(.085,.523),(.128,.523),
                      (.131,.52),(.141,.52),(.144,.523),(.849,.523),(.854,.53),(.869,.53),(.88,.523),(.913,.605),(.917,.61)],112)
    spin('cast',O,Y,[(0,.679),(.019,.682)],96)
    spin('iron',O,Y,[(.905,.851),(.916,.879),(.93,.879)],96)
    hoop('iron',(0,.082,0),X,Z,.536,.009,116)
    hoop('black',(0,.136,0),X,Z,.52,.004,112)
    hoop('black',(0,.858,0),X,Z,.527,.004,112)
    spin('iron',O,Y,[(.033,.706),(.036,.709),(.054,.709),(.056,.706)],112,True)
    spin('iron',O,Y,[(.758,.522),(.764,.536),(.789,.536),(.795,.522)],112,True)
    for j in range(12):
        a=(j+.5)*tau/12
        d=radial(a)
        t=V((cos(a),0,sin(a)))
        fastener(d*.535+Y*.776,d,.011)
        mesh('iron',[[d*r+Y*h+t*w for r,h in ((.516,.652),(.516,.914),(.756,.914),(.756,.889))]
                     for w in (-.015,.015)],.005,seg=2)
    # Curved inspection hatch with a perimeter seal, four screws and a vent bank.
    for j in range(3):
        origin=tau*j/3-.21
        for m,r,half,top,base in (('black',.528,.292,.639,.288),('iron',.534,.277,.63,.298)):
            mesh(m,[[radial(origin+half*(i/6-1))*radius+Y*y
                     for radius,y in ((r-.008,base),(r,base),(r,top),(r-.008,top))] for i in range(13)])
        for s in (-1,1):
            d=radial(origin+s*.228)
            for y in (.321,.603):
                fastener(d*.533+Y*y,d,.011)
        for i in range(5):
            mesh('black',[[radial(origin+(.017*k))*radius+Y*(.366+.032*i+y)
                           for radius,y in ((.532,0),(.535,0),(.535,.011),(.532,.011))] for k in range(-9,10)])
    for k in range(16):
        direction = radial((k+.5)*tau/16)
        fastener(direction*.625+Y*.072,Y,.034)
        fastener(direction*.742+Y*.907,-Y,.029)
    for k in range(220):
        # A hand-worn lip, broken up into shallow chips of exposed endgrain.
        a=(k+rng.uniform(.0,.3))*tau/220
        arc=rng.uniform(.0017,.018)
        h=rng.uniform(.0016,.0053)
        mesh('rim',[[radial(t)*r+Y*y for r,y in ((1.7516,1.094),(1.7535,1.094-h),(1.749,1.094-h))] for t in (a,a+arc)])
    finish('Island')

def left_wall():
    # Isolate each recipe's local variables, sharing the metric kit and batches.
    def build(part):
        return runpy.run_path(str(Path(__file__).with_name(part+'.py')), init_globals=globals())
    shelves = build('shelving')
    build('precision')
    build('toolwall')
    shelves['supplies']()
    build('optics')
    assert not P, 'Unassigned material group on the west wall'

def entry():
    # Coordinates local to the baggage wall, right of the workshop entrance.
    box('iron',(0,1.818,-.076),(.929,.082,.028),.006)
    for side in (-1,1):
        box('cast',(side*.421,1.818,-.035),(.06,.128,.081),.004)
        fastener((side*.421,1.818,-.09),-Z,.013)
    for x in (-.26,0,.26):
        box('nickel',(x,1.81,-.095),(.041,.091,.016),.005)
        cable('iron',[(x,1.849,-.101),(x,1.775,-.106),(x,1.75,-.124),(x,1.739,-.155),(x,1.751,-.177),(x,1.797,-.196)],.009,10)
        rod('nickel',(x,1.791,-.193),(x,1.815,-.204),.013,10)
    finish('Hooks')
    for j in (-1,0,1): box('oak',(0,.441,-.358+j*.115),(.908,.055,.11),.006)
    for x in (-.379,.379):
        for z in (-.451,-.264):
            box('cast',(x,.223,z),(.042,.398,.047),.003)
            box('iron',(x,.016,z),(.078,.032,.087),.003)
            fastener((x,.371,z-.024))
        box('iron',(x,.399,-.358),(.086,.036,.354),.004)
        box('iron',(x,.128,-.358),(.044,.047,.186),.004)
    box('iron',(0,.128,-.358),(.8,.033,.036),.003)
    finish('Settle')

central()
left_wall()
entry()
bpy.context.view_layer.update()
assert sum(len(ob.data.polygons) for ob in scene.objects) < 195000
bpy.ops.export_scene.fbx(filepath=str(out/'Joinery.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
                        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
                        use_space_transform=True,bake_space_transform=True,
                        mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False)

if '--qa' in sys.argv:
    import json
    sys.path.insert(0, sys.argv[sys.argv.index('--qa')+1])
    import qa_check
    if review:
        review.mkdir(parents=True,exist_ok=True)
    for label,batches in assemblies.items():
        if label in ('Board','WheelLeft','WheelRight','Reserve'):
            continue
        # The magnifier and mat rest on the bare bench. Check these in situ.
        objects=list(batches)
        if label=='Fitout':
            for section in ('Station','Board','WheelLeft','WheelRight'):
                objects.extend(assemblies[section])
        if label=='Stock':
            objects.extend(assemblies['Reserve'])
        report=qa_check.run(objects=[o.name for o in objects],profile="game",eps=.0001,tol=.003)
        print("QA",label,len(report["errors"]),"errors",len(report["warnings"]),"warnings")
        if review:
            (review/(label+'-qa.json')).write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding='utf8')

if review:
    review.mkdir(parents=True,exist_ok=True)
    scene.world=bpy.data.worlds.new("Workshop bounce")
    if not scene.world.node_tree:
        scene.world.use_nodes=True
    next(n for n in scene.world.node_tree.nodes if n.type=='BACKGROUND').inputs['Color'].default_value=(.185,.205,.258,1)
    box("iron",(0,-.039,0),(16,.078,16))
    finish('Ground')
    box("iron",(0,2.5,.082),(9,5,.16))
    finish('Back')
    def place(ob,point,target):
        ob.location=V(convert(point))
        ob.rotation_euler=(V(convert(target))-ob.location).to_track_quat('-Z','Y').to_euler()
    for light,pos,energy,colour,size in (
         ('Warm return',(-2.3,3.9,-1.91),375,(1,.71,.46),2.8),
         ('Ceiling',(2.75,2.98,-2.2),185,(.72,.83,1),2),
         ('Apron bounce',(-.72,.71,-2.764),38,(.88,.91,1),1.15),
         ('Panorama',(-1.87,3.15,2.2),490,(1,.7,.38),2.1)):
        data=bpy.data.lights.new(light,'AREA')
        data.energy=energy
        data.color=colour
        data.shape='DISK'
        data.size=size
        ob=bpy.data.objects.new(light,data)
        scene.collection.objects.link(ob)
        place(ob,pos,(0,.54,0))
    task=bpy.data.lights.new('Workshop task light','SPOT')
    task.energy=12
    task.color=(1,.8,.54)
    task.spot_size=104*pi/180
    task.spot_blend=.64
    task.shadow_soft_size=.055
    shade=bpy.data.objects.new('Task beam',task)
    scene.collection.objects.link(shade)
    place(shade,(.944,1.374,-.664),(.733,.925,-.734))
    cam=bpy.data.objects.new('Frame',bpy.data.cameras.new('Lens'))
    scene.collection.objects.link(cam)
    scene.camera=cam
    scene.render.engine='CYCLES'
    scene.cycles.samples=5
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1248
    scene.render.resolution_y=768
    scene.render.resolution_percentage=100
    scene.view_settings.exposure=-.54
    for name,visible,pos,target,lens in (
        ('workbench',{'Island','Ground','Back'},(-1.02,2.25,-5.164),(0,.756,-.09),45),
        ('bearing',{'Island','Ground','Back'},(-.62,.59,-2.82),(0,.455,-.01),47),
        ('stores',{'Stock','Reserve','Back','Ground'},(-1.4,1.775,-4.86),(0,1.352,-.53),35),
        ('shelf',{'Station','Fitout','Back','Ground'},(-.78,1.79,-2.15),(-1.22,1.367,-.65),51),
        ('joinery',{'Station','Back','Ground'},(-.46,1.548,-5.155),(.015,1.103,-.47),38),
        ('fitout',{'Station','Fitout','Back','Ground'},(.675,1.702,-5.291),(.04,1.064,-.48),37),
        ('mechanics',{'Station','Fitout','Back','Ground'},(-.127,1.75,-3.35),(.644,1.425,-.45),47),
        ('hooks',{'Hooks','Settle','Back','Ground'},(-.62,1.4,-3.75),(0,.906,-.13),36)):
        if '--west' in sys.argv and name in ('workbench','bearing','hooks'):
            continue
        shade.hide_render='Fitout' not in visible
        if 'Fitout' in visible:
            visible.update(('Board','WheelLeft','WheelRight'))
        for label,objects in assemblies.items():
            for ob in objects:
                ob.hide_render=label not in visible
        assemblies['Back'][0].location=V(convert((0,0,2.451 if 'Island' in visible else 0)))
        cam.data.lens=lens
        place(cam,pos,target)
        scene.render.filepath=str(review/(name+'.png'))
        bpy.ops.render.render(write_still=True)
