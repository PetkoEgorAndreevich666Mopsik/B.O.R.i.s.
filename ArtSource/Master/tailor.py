"""blender -b --factory-startup --python tailor.py -- <BORIS_MASTER_STUDY>
Use the actual Unity topology and UV seams so that bake indices are stable.
The right pattern is mirrored at construction time. Coordinates are in metres.
"""
from pathlib import Path
from math import sqrt, sin, cos
import sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

src = Path(sys.argv[sys.argv.index('--')+1])
here = Path(__file__).resolve().parent
out = here.parents[1] / 'Assets/_Project/Resources'
if bpy.data.filepath or not bpy.app.background:
    raise RuntimeError('Run in a new Blender background process.')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene = bpy.context.scene
scene.unit_settings.length_unit='MILLIMETERS'
scene.unit_settings.system='METRIC'
palette = dict(chestnut='6c3921',suede='95613e',binding='3d241c',linen='b58759',
               brass='b77b36',skin='ad674c',canvas='233857',hem='162742')
for name, rgb in palette.items():
    m=bpy.data.materials.new(name)
    m.use_nodes=True
    color=tuple((int(rgb[k:k+2],16)/255)**2.2 for k in (0,2,4))+(1,)
    m.diffuse_color=color
    shader=m.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value=color
    shader.inputs['Metallic'].default_value=.78 if name=='brass' else 0
    shader.inputs['Roughness'].default_value=.78 if name in ('canvas','hem') else .5

# Golden angle, cosine-distributed hemisphere. Stop before a nearby finger
# across the hand can paint a permanent dark line through a relaxed pose.
samples=32
rays=[(sqrt(r)*cos(j*2.39996323),sqrt(r)*sin(j*2.39996323),sqrt(1-r))
      for j in range(samples) for r in [(j+.5)/samples]]
def accessibility(p,n,faces):
    tree=BVHTree.FromPolygons(p.tolist(),faces,all_triangles=True)
    result=np.empty(len(p),np.float32)
    for i in range(len(p)):
        a=Vector(n[i]).normalized()
        b=a.orthogonal().normalized()
        c=a.cross(b)
        org=Vector(p[i])+a*.00032
        hits=0
        for x,y,z in rays:
            d=tree.ray_cast(org,b*x+c*y+a*z,.034)[3]
            if d is not None:
                hits+=(1-d/.034)**1.55
        result[i]=max(.40,1.-.79*hits/samples)
    return result

arm=bpy.data.armatures.new('C07')
rig=bpy.data.objects.new('Master | R',arm)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for name,start,end in [('Sleeve',-.49,-.165),('Wrist',-.165,-.017),('Palm',-.017,.085)]:
    bone=arm.edit_bones.new(name)
    bone.head=(0,start,0)
    bone.tail=(0,end,0)
    if name!='Sleeve':
        bone.parent=arm.edit_bones['Sleeve' if name=='Wrist' else 'Wrist']
        bone.use_connect=True
bpy.ops.object.mode_set(mode='OBJECT')

def build(name, filename, materials):
    with (src/filename).open('rb') as f:
        count,slots,shapes=np.fromfile(f,'<i4',3)
        def vec(): return np.fromfile(f,'<f4',count*3).reshape(-1,3)[:,[0,2,1]]
        base,norm=vec(),vec()
        uv=np.fromfile(f,'<f4',count*2).reshape(-1,2)
        weights=np.fromfile(f,'<f4',count)
        faces,indices=[],[]
        for slot in range(slots):
            size=int(np.fromfile(f,'<i4',1)[0])
            faces.extend(np.fromfile(f,'<i4',size).reshape(-1,3)[:,::-1].tolist())
            indices.extend([slot]*(size//3))
        keys=[(base+vec(),norm+vec()) for _ in range(shapes)]
        assert not f.read(1)
    ao=accessibility(base,norm,faces)
    if keys:
        a,b,c=[accessibility(p,n,faces) for p,n in keys]
        ao=ao*.24+a*.25+b*.36+c*.15
    baked=np.rint(255*ao).astype('u1')
    (out/('Master'+name+'AO.bytes')).write_bytes(baked.tobytes())
    print(name,len(base),len(faces),'AO min/avg',baked.min(),baked.mean())
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(base.tolist(),[],faces)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(obj)
    obj.parent=rig
    if not keys: obj.location.y=-.017
    for mat in materials.split(): mesh.materials.append(bpy.data.materials[mat])
    for poly,idx in zip(mesh.polygons,indices):
        poly.material_index=idx
        poly.use_smooth=True
    layer=mesh.uv_layers.new(name='Cut in metres')
    for loop in mesh.loops: layer.data[loop.index].uv=uv[loop.vertex_index]
    colors=mesh.color_attributes.new(name='Accessibility',type='FLOAT_COLOR',domain='POINT')
    for col,v in zip(colors.data,ao): col.color=(v,v,v,1)
    if keys:
        obj.shape_key_add(name='Relax')
        for label,(positions,_) in zip(('Cradle','Wrap','Pinch'),keys):
            key=obj.shape_key_add(name=label)
            key.data.foreach_set('co',np.ascontiguousarray(positions).ravel())
        obj.vertex_groups.new(name='Palm').add(list(range(count)),1.,'REPLACE')
    else:
        for label,table in [('Wrist',1-weights),('Sleeve',weights)]:
            group=obj.vertex_groups.new(name=label)
            for i,w in enumerate(table):
                if w>0: group.add([i],float(w),'REPLACE')
    obj.modifiers.new('Articulation','ARMATURE').object=rig
    return obj

glove=build('Hand','glove.mesh','chestnut suede binding linen brass')
build('Sleeve','sleeve.mesh','skin canvas hem linen brass')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.clip_start=.001
            view.region_3d.view_distance=.52
            view.region_3d.view_location=Vector((0,-.045,0))
            view.region_3d.view_rotation=Vector((.5,.2,-1)).to_track_quat('-Z','Y')
            view.shading.color_type='MATERIAL'
            view.shading.show_cavity=True
            view.overlay.show_overlays=False
bpy.context.view_layer.objects.active=glove
glove.select_set(True)
bpy.ops.wm.save_as_mainfile(filepath=str(here/'Master.blend'),compress=True)
