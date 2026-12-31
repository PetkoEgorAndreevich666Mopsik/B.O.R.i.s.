"""Furniture for C-07, metres / Y up. Blender 5.3, no extensions required.
blender -b --factory-startup --python-exit-code 1 -P ArtSource/Workstations/workstations.py
Append -- --review DIRECTORY for a Cycles contact sheet and optional --qa PATH
to the installed blender-asset-qa/scripts directory. No exports depend on it.
Pass --entry after -- to build only Entry.fbx (09 and the baggage wall).
Pass --envelope after -- to build the fitted ceiling and floor trim of series 47.
"""
from math import sin, cos, pi, tau, atan2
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
coats.update(steelbody='aeaba5',workmat='393839')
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
            radial_skin = label=='Island' and m in ('dark','steelbody') and abs(f.normal.z)<.96
            if radial_skin:
                mid=f.calc_center_median()
                angle=atan2(-mid.x,mid.y)
            for loop in f.loops:
                x,z,y=loop.vert.co
                if radial_skin:
                    # Keep triangles at the cylindrical seam in the same UV tile.
                    t=(atan2(-x,z)-angle+pi)%tau-pi+angle
                    loop[uv].uv = (t/tau+.5,y) if m=='steelbody' else (4*t/tau,(y-.959)*.52+.435)
                elif label=='Island' and m in ('dark','workmat'):
                    scale=3.51 if m=='dark' else 2.04
                    loop[uv].uv = (.5-x/scale,.5-z/scale)
                else:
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
            mat.metallic = dict(nickel=.69,cast=.42,iron=.48,green=.25,alloy=.47,brass=.63,steelbody=.72).get(m,.04)
            mat.roughness = dict(nickel=.34,green=.33,rubber=.74).get(m,.46)
            if not mat.node_tree:
                mat.use_nodes = True
            shader = next(k for k in mat.node_tree.nodes if k.type=='BSDF_PRINCIPLED')
            shader.inputs['Base Color'].default_value=mat.diffuse_color
            shader.inputs['Metallic'].default_value=mat.metallic
            shader.inputs['Roughness'].default_value=mat.roughness
            if m in ('glass','sight'):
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
    # 03, final stationary design. Retain the working and transport datums.
    runpy.run_path(str(Path(__file__).with_name('pedestal.py')),init_globals=globals())
    # A round-over above and a tucked-under cove leave a substantial flat edge.
    spin('dark',O,Y,[(.959,1.681),(.959,1.723),(.960,1.733),(.964,1.741),
         (.970,1.748),(.978,1.753),(.986,1.755),(1.078,1.755),
         (1.085,1.754),(1.092,1.751),(1.0968,1.746),(1.100,1.740),
         (1.101,1.734),(1.101,1.721)],224)
    # Short nicks at the arris, with long stretches of intact oil finish.
    # Keep the same seeded samples for the subsequent left-wall recipes.
    for k in range(220):
        a=(k+rng.uniform(.0,.3))*tau/220
        arc=rng.uniform(.0017,.018)
        h=rng.uniform(.0016,.0053)
        if sin(a*9.0-.38)+.9*cos(a*21.0)+.5*sin(43*a)<.34:
            continue
        mesh('rim',[[radial(t)*r+Y*y for r,y in ((1.7492,1.0945),(1.753,1.093-h*w),
                                                   (1.747,1.092-h*w))]
                     for t,w in ((a,.04),(a+arc*.45,1),(a+arc,.17))])
    # Thin inset fixed mat, with a proud rolled lip and a compression groove.
    # No metallic index ring, turntable, notches or graspable lever.
    spin('workmat',O,Y,[(1.098,.928),(1.102,.937),(1.103,.932),
          (1.103,.909),(1.103,.892)],192)
    spin('rubber',O,Y,[(1.099,.919),(1.102,.919),(1.1038,.922),(1.104,.926),
          (1.1036,.928),(1.1055,.930),(1.107,.932),(1.1073,.939),
          (1.1064,.942),(1.104,.945),(1.101,.947),(1.100,.947)],192,True)
    # Reinforcement against warping stays inboard of the moving A-02 cassette.
    spin('iron',O,Y,[(.958,1.065),(.946,1.065),(.943,1.068),(.943,1.079),
                     (.946,1.082),(.961,1.082)],144,True)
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

entry_only = '--entry' in sys.argv
if '--nook' in sys.argv:
    runpy.run_path(str(Path(__file__).with_name('nook.py')),init_globals=globals())
    raise SystemExit(0)

envelope_only = '--envelope' in sys.argv
if envelope_only:
    runpy.run_path(str(Path(__file__).with_name('envelope.py')),init_globals=globals())
    assert not P, 'Unassigned architectural geometry'
elif entry_only:
    coats.update(hide='70432e',wool='273444',jacket='c18732',zinc='9a968e',carbon='464445',
                 vermilion='b94126',patina='696461',seal='222126',sight='3f4649')
    for recipe in ('arrival','casecart','portal'):
        runpy.run_path(str(Path(__file__).with_name(recipe+'.py')),init_globals=globals())
        assert not P, 'Unassigned material in '+recipe
else:
    central()
    left_wall()
    entry()
bpy.context.view_layer.update()
assert sum(len(ob.data.polygons) for ob in scene.objects) < 195000
asset = 'Envelope.fbx' if envelope_only else 'Entry.fbx' if entry_only else 'Joinery.fbx'
bpy.ops.export_scene.fbx(filepath=str(out/asset),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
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
    if '--island' in sys.argv:
        # Match BenchFinishes in Cycles, after export. The west wall shares
        # the original dark material, so change only the island's slots.
        for slot,map_name,tint,contrast,metal,relief in (
                ('dark','BenchOak',(68,45,35),5.4,0,.00063),
                ('workmat','BenchMat',(29,32,35),2.2,0,.00039),
                ('steelbody','BenchSteel',(208,202,196),2.8,.53,.00019)):
            mat=mats[slot].copy()
            bpy.data.objects['Island_'+slot].data.materials[0]=mat
            nodes=mat.node_tree.nodes
            link=mat.node_tree.links.new
            shader=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
            shader.inputs['Metallic'].default_value=metal
            if slot=='workmat':
                shader.inputs['Specular IOR Level'].default_value=.18
            image=nodes.new('ShaderNodeTexImage')
            image.image=bpy.data.images.load(str(out/(map_name+'.png')))
            image.image.colorspace_settings.name='Non-Color'
            rgb=nodes.new('ShaderNodeSeparateColor')
            link(image.outputs['Color'],rgb.inputs[0])

            # Base colour * exp2((R - .5) * contrast), roughness = 1 - G.
            exponent=nodes.new('ShaderNodeMath')
            exponent.operation='MULTIPLY_ADD'
            link(rgb.outputs[0],exponent.inputs[0])
            exponent.inputs[1].default_value=contrast
            exponent.inputs[2].default_value=-.5*contrast
            gain=nodes.new('ShaderNodeMath')
            gain.operation='POWER'
            gain.inputs[0].default_value=2
            link(exponent.outputs[0],gain.inputs[1])
            color=nodes.new('ShaderNodeVectorMath')
            color.operation='SCALE'
            color.inputs[0].default_value=[((c/255+.055)/1.055)**2.4 for c in tint]
            link(gain.outputs[0],color.inputs['Scale'])
            link(color.outputs[0],shader.inputs['Base Color'])
            rough=nodes.new('ShaderNodeMath')
            rough.operation='SUBTRACT'
            rough.inputs[0].default_value=1
            link(rgb.outputs[1],rough.inputs[1])
            link(rough.outputs[0],shader.inputs['Roughness'])
            bump=nodes.new('ShaderNodeBump')
            bump.inputs['Distance'].default_value=relief
            link(rgb.outputs[2],bump.inputs['Height'])
            link(bump.outputs['Normal'],shader.inputs['Normal'])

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
    if entry_only:
        for key,location in (('Handle',(-.179,1.173,0)),('Crank',(-.601,1.115,.134))):
            for ob in assemblies[key]:ob.location=V(convert(location))
    leaf_groups={'Jamb','Panel','Wing','Clamp','Lower','Upper','Handle','Crank','Ground'}
    for name,visible,pos,target,lens in (
        ('door',leaf_groups,(.88,1.66,3.932),(0,1.357,0),28),
        ('hall',leaf_groups,(-.81,1.582,-3.907),(0,1.336,0),28),
        ('lock',leaf_groups,(-.87,1.293,1.12),(-.28,1.164,0),51),
        ('cart',{'Cart','Ground'},(.72,.906,-1.592),(0,.401,0),39),
        ('set',{'Hooks','Settle','Ground','Back'},(.912,1.57,-3.57),(0,1.133,-.18),29),
        ('workbench',{'Island','Ground','Back'},(-1.02,2.25,-5.164),(0,.756,-.09),45),
        ('bearing',{'Island','Ground','Back'},(-.62,.59,-2.82),(0,.455,-.01),47),
        ('bolts',{'Island','Ground','Back'},(-1.15,.374,-1.22),(-.368,.105,-.51),46),
        ('binding',{'Island','Ground','Back'},(-.843,1.565,-2.26),(-.539,1.11,-1.17),49),
        ('stores',{'Stock','Reserve','Back','Ground'},(-1.4,1.775,-4.86),(0,1.352,-.53),35),
        ('shelf',{'Station','Fitout','Back','Ground'},(-.78,1.79,-2.15),(-1.22,1.367,-.65),51),
        ('joinery',{'Station','Back','Ground'},(-.46,1.548,-5.155),(.015,1.103,-.47),38),
        ('fitout',{'Station','Fitout','Back','Ground'},(.675,1.702,-5.291),(.04,1.064,-.48),37),
        ('mechanics',{'Station','Fitout','Back','Ground'},(-.127,1.75,-3.35),(.644,1.425,-.45),47),
        ('hooks',{'Hooks','Settle','Back','Ground'},(-.62,1.4,-3.75),(0,.906,-.13),36)):
        if entry_only != (name in ('door','hall','lock','cart','set')):
            continue
        if '--island' in sys.argv and 'Island' not in visible:
            continue
        if '--west' in sys.argv and ('Island' in visible or name=='hooks'):
            continue
        shade.hide_render='Fitout' not in visible
        if 'Fitout' in visible:
            visible.update(('Board','WheelLeft','WheelRight'))
        for label,objects in assemblies.items():
            for ob in objects:
                ob.hide_render=label not in visible
        assemblies['Back'][0].location=V(convert((0,0,2.451 if 'Island' in visible else .023 if entry_only else 0)))
        cam.data.lens=lens
        place(cam,pos,target)
        scene.render.filepath=str(review/(name+'.png'))
        bpy.ops.render.render(write_still=True)
