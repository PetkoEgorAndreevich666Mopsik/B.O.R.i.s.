"""Regenerate in a fresh Blender process with --factory-startup.
blender -b --factory-startup -P ArtSource/Zhuzha/build_zhuzha.py -- [destination]
A separate destination is recommended when editing the original by hand.
"""
import sys
from math import cos, sin, pi
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

if not bpy.app.background or bpy.data.filepath:
    raise RuntimeError("Use an empty background process only")
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import zh_parts as geo
import shell
import brushes
import air_module
import bin_module
import service_poses


def unwrap_line(mesh):
    """Give the thin coil its own UV strip, distinct from the end caps."""
    sides = 8
    last = len(mesh.vertices)//sides-1
    uv = mesh.uv_layers.active.data
    for poly in mesh.polygons:
        rows = {i//sides for i in poly.vertices}
        seam = {0,sides-1}.issubset({i%sides for i in poly.vertices})
        for loop in poly.loop_indices:
            row,col = divmod(mesh.loops[loop].vertex_index,sides)
            if len(rows)==1:
                a = col*2*pi/sides
                xy = (.05+.1*(row==last)+.026*cos(a), .09+.026*sin(a))
            else:
                xy = (.02+.96*row/last, .25+.05*(sides if seam and col==0 else col))
            uv[loop].uv=xy


def expressions(eye):
    """Local shape keys keep both pupils independently editable."""
    eye.shape_key_add(name='Basis',from_mix=False)
    for name in ('Smile','Blink','LookDown'):
        key=eye.shape_key_add(name=name,from_mix=False)
        key.value=0
        for v in key.data:
            x,y,z=v.co*1000
            if name=='Smile':
                x*=1.36
                z=.215*z+10-.032*x*x
            elif name=='Blink':
                z*=.14
            else:
                z=.57*z-25
            v.co=Vector((x,y-.0032*(x*x+z*z),z))*.001


def assemble(group):
    models = {}
    for name, meshes in geo.parts.items():
        bm = bmesh.new()
        mats = []
        for mesh in meshes:
            lookup = []
            for material in mesh.materials:
                if material not in mats:
                    mats.append(material)
                lookup.append(mats.index(material))
            for poly in mesh.polygons:
                poly.material_index = lookup[poly.material_index]
            bm.from_mesh(mesh)
            bpy.data.meshes.remove(mesh)
        bmesh.ops.translate(bm, verts=list(bm.verts), vec=-geo.pivots[name])
        if any(not edge.is_manifold for edge in bm.edges):
            raise ValueError("Open edge in " + name)
        data = bpy.data.meshes.new(name)
        for mat in mats:
            data.materials.append(mat)
        bm.to_mesh(data)
        bm.free()
        data.update()
        obj = models[name] = bpy.data.objects.new(name,data)
        group.objects.link(obj)
        obj.location = geo.pivots[name]
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        mod = obj.modifiers.new('Weighted highlights','WEIGHTED_NORMAL')
        mod.keep_sharp = True
        mod.weight = 22
    bpy.context.view_layer.update()
    return models


def build():
    args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    root = Path(args[0]) if args else Path(__file__).resolve().parents[2]
    source = root / 'ArtSource/Zhuzha/ZhuzhaFit.blend'
    export = root / 'Assets/_Project/Art/Models/ZhuzhaFit.fbx'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.length_unit = 'MILLIMETERS'
    group = bpy.data.collections.new('Zhuzha | Шмель · 02')
    scene.collection.children.link(group)
    geo.init_materials()
    shell.build()
    brushes.build()
    air_module.build()
    bin_module.build()
    models = assemble(group)
    if '--block' not in args:
        bpy.context.view_layer.objects.active = models['Hull']
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=.95, island_margin=.001, scale_to_bounds=True)
        bpy.ops.object.mode_set(mode='OBJECT')
        unwrap_line(models['LineL'].data)
        export.parent.mkdir(parents=True,exist_ok=True)
        bpy.ops.export_scene.fbx(filepath=str(export),object_types={'MESH'},
                                  axis_forward='-Z',axis_up='Y',apply_unit_scale=True,
                                  apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
                                  mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False)
    for name,obj in models.items():
        parent = geo.parents[name]
        if parent:
            obj.parent=models[parent]
            obj.location=geo.pivots[name]-geo.pivots[parent]
        obj.select_set(False)
    for side in ('L','R'):
        expressions(models['Eye'+side])
    bpy.context.view_layer.objects.active = models['Hull']
    service_poses.timeline(scene, models)
    bpy.context.view_layer.update()
    for area in bpy.context.screen.areas if bpy.context.screen else ():
        if area.type == 'VIEW_3D':
            view = area.spaces.active
            view.region_3d.view_location = (0,0,.223)
            view.region_3d.view_rotation = Vector((.57,-1,-.29)).to_track_quat('-Z','Y')
            view.region_3d.view_distance = 1.4
            view.shading.color_type = 'MATERIAL'
            view.shading.studio_light = 'paint.sl'
            view.shading.show_cavity = True
            view.shading.cavity_type = 'BOTH'
            view.overlay.show_overlays = False
            view.clip_start = .001
    # Keep the opening pose centred at ground level. Catch detached wheels,
    # collapsed meshes and accidental changes to the scale before saving.
    for name in ('WheelL','WheelR','BrushL','BrushR','CasterWheel'):
        wheel = models[name]
        ground = min((wheel.matrix_world @ v.co).z for v in wheel.data.vertices)
        if abs(ground) > .00005:
            raise ValueError(f"{name} ground contact: {ground*1000:.3f} mm")
    source.parent.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(source),compress=True)
    print('Zhuzha:',len(models),'assemblies,',sum(len(o.data.loop_triangles) for o in models.values()),'triangles')


build()
