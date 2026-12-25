"""Build the C-07 reception console in a fresh Blender background process.

blender -b --factory-startup -P ArtSource/C07Console/build_console.py
All profiles are in mm, specified as (right, up, depth towards the operator).
The Unity importer converts this to (X,Y,-Z). Moving parts have local pivots.
"""
from math import cos, sin, pi, sqrt, copysign, radians
from pathlib import Path
from random import Random
import bpy
import bmesh
from mathutils import Vector
import numpy as np

if not bpy.app.background:
    raise RuntimeError('Run in a new Blender background process.')
ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / 'Assets/_Project/Resources/C07Console'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
rng = Random(207)
materials = {}
assemblies = {}


def pigment(name, rgb, metal=0, gloss=40, light=0):
    def linear(n):
        t = int(n, 16)/255
        return t/12.92 if t < .04045 else ((t+.055)/1.055)**2.4

    m = materials[name] = bpy.data.materials.new(f'C07_{name}_{rgb}_{metal:02}_{gloss:02}')
    m.diffuse_color = (*[linear(rgb[i:i+2]) for i in (0, 2, 4)], 1.)
    shader = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    shader.inputs['Base Color'].default_value = m.diffuse_color
    shader.inputs['Metallic'].default_value = metal/100
    shader.inputs['Roughness'].default_value = 1-gloss/100
    if light:
        shader.inputs['Emission Color'].default_value = m.diffuse_color
        shader.inputs['Emission Strength'].default_value = light


pigment('Frame',     '4B4947', 32, 42)
pigment('Enamel',    '57524E', 21, 53)
pigment('Leather',   '592D2A',  0, 21)
pigment('Bare',      'B79578', 72, 64)
pigment('Steel',     '806F61', 65, 51)
pigment('Throat',    '151314', 12, 22)
pigment('Rubber',    '302D2B',  2, 32)
pigment('Key',       '3E3834', 14, 54)
pigment('Sage',      '49513F', 24, 61)
pigment('Crimson',   'A43926', 21, 58)
pigment('Paper',     'E8D4AE',  0, 17)
pigment('Card',      'B69163',  0, 26)
pigment('Glass',     '1B1009', 15, 87)
pigment('Amber',     'FFA30E',  0, 52, 1.8)
pigment('Selection', '403328',  5, 30)
pigment('Pointer',   'FFCC7F',  8, 50, .4)
pigment('Filament',  'B05D12', 21, 74, .9)


def point(p):
    x, y, d = p
    return Vector((-x, d, y)) * .001


def assembly(name, pivot=(0, 0, 0)):
    global active
    if name not in assemblies:
        assemblies[name] = point(pivot), bmesh.new(), []
    active = assemblies[name]


def solid(verts, faces, color, bevel=0, segments=2):
    """Add one solid, with separate vertex islands for the seams of fitted parts."""
    origin, target, slots = active
    if color not in slots:
        slots.append(color)
    b = bmesh.new()
    points = [b.verts.new(point(p) - origin) for p in verts]
    for face in faces:
        b.faces.new([points[i] for i in face])
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
    if bevel:
        edges = [e for e in b.edges if e.calc_face_angle(0) > .66]
        if edges:
            bmesh.ops.bevel(b, geom=edges, offset=.001*bevel, segments=segments,
                            affect='EDGES', profile=.5, clamp_overlap=True)
    bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 4])
    b.normal_update()
    vmap = {v: target.verts.new(v.co) for v in b.verts}
    material_index = slots.index(color)
    for f in b.faces:
        face = target.faces.new([vmap[v] for v in f.verts])
        face.material_index = material_index
        face.smooth = True
    b.free()


def loft(rings, color, bevel=0, loop=False, **kw):
    width = len(rings[0])
    faces = []
    for j in range(len(rings) if loop else len(rings)-1):
        a, b = j*width, ((j+1) % len(rings))*width
        for i in range(width):
            k = (i+1) % width
            faces.append((a+i, a+k, b+k, b+i))
    if not loop:
        faces.extend([range(width), range((len(rings)-1)*width, len(rings)*width)])
    solid([v for ring in rings for v in ring], faces, color, bevel, **kw)


def rect(w, h, radius, n=5):
    if not radius:
        return [(w*i/2, h*j/2) for i,j in ((1,1), (-1,1), (-1,-1), (1,-1))]
    assert min(w, h) > 2*radius
    return [(i*(w*.5-radius)+radius*cos((a+k/n)*pi*.5),
             j*(h*.5-radius)+radius*sin((a+k/n)*pi*.5))
            for a, (i,j) in enumerate(((1,1), (-1,1), (-1,-1), (1,-1))) for k in range(n+1)]


def offset(p, u, v, z, axis):
    x, y, d = p
    if axis == 'y':
        return (x+u, y+z, d+v)
    if axis == 'x':
        return (x+z, y+v, d+u)
    return x+u, y+v, d+z


def extrude(p, poly, thickness, color, bevel=0, axis='d', angle=0, **kw):
    c, s = cos(angle), sin(angle)
    loft([[offset(p, u*c-v*s, v*c+u*s, z, axis) for u,v in poly]
          for z in (-thickness*.5, thickness*.5)], color, bevel, **kw)


def box(p, w, h, t, color, radius=0, bevel=0, **kw):
    extrude(p, rect(w, h, radius), t, color, bevel, **kw)


def frame(p, w, h, t, r, border, color, bevel=0, axis='d', **kw):
    loft([[offset(p, u, v, z, axis) for u,v in rect(w-2*k, h-2*k, max(.25, r-k))]
          for k,z in [(0,-t/2), (0,t/2), (border,t/2), (border,-t/2)]],
         color, bevel, loop=True, **kw)


def oval(rx, ry=None, n=24):
    return [(rx*cos(i*2*pi/n), (ry or rx)*sin(i*2*pi/n)) for i in range(n)]


def turn(p, profile, color, axis='d', n=28, loop=False, bevel=0):
    loft([[offset(p, u, v, z, axis) for u,v in oval(r, n=n)] for z,r in profile],
         color, bevel, loop=loop)


def disk(p, r, t, color, axis='d', n=24, bevel=0):
    turn(p, [(-t/2,r),(t/2,r)], color, axis, n, bevel=bevel)


def screw(x, y, d, size=1):
    disk((x,y,d+.4), 11*size, 2, 'Throat', n=16)
    turn((x,y,d), [(.2,9.3*size), (3,9.3*size), (4.6,7.1*size), (5,5*size)], 'Bare', n=16)
    cross = [(a,b) for a,b in ((1,5),(1,1),(5,1),(5,-1),(1,-1),(1,-5),
                               (-1,-5),(-1,-1),(-5,-1),(-5,1),(-1,1),(-1,5))]
    extrude((x,y,d+5.1), [(u*size,v*size) for u,v in cross], 1, 'Throat',
            angle=rng.uniform(-.86,.86))


def cabinet():
    assembly('Cabinet')
    box((0,0,48), 1320, 1020, 96, 'Frame', 62, 10, segments=4)
    box((0,38,97), 1282, 914, 25, 'Throat', 37, 6)
    # Hinge axis remains on the right jamb when unlocking the service panel.
    assembly('Fascia', (643, 0, 108))
    box((0,38,112), 1272, 906, 26, 'Enamel', 34, 5, segments=3)
    frame((0,38,124.5), 1262, 896, 2, 29, 2.2, 'Steel', .6)
    for x in (-606, 606):
        for y in (462, 20, -280):
            screw(x,y,125, .92)
    for cy in (-186, 296):
        assembly('Cabinet')
        box((625,cy,105), 55, 132, 35, 'Steel', 9, 3)
        disk((642,cy,112), 10, 137, 'Throat', 'y')
        for sign in (1,-1):
            disk((642,cy+sign*47,112), 17, 29, 'Bare', 'y', bevel=2)
            disk((642,cy+sign*32,112), 15.5, 3, 'Throat', 'y')
        assembly('Fascia')
        disk((642,cy,112), 17, 59, 'Steel', 'y', bevel=2)
        box((625,cy,127), 32, 55, 8, 'Steel', 5, 1)
        screw(617,cy,131,.58)
    # Louvres are folded over the openings, rather than inked lines.
    for i in range(9):
        y = 372-25*i
        box((563,y-2,126), 86, 14, 4, 'Throat', 6, 1)
        loft([[(563+x,y+v+shift,z) for x,v in rect(w,h,r,4)]
              for z,w,h,r,shift in [(123,85,13,6,4),(131,83,10,4,3),(137,76,5,2,1)]],
             'Steel')
        box((563,y+2.6,137), 73, 1.3, 1, 'Bare')
    disk((566,85,126), 25, 4, 'Steel', n=36, bevel=1.5)
    disk((566,85,128), 22.7, 1.4, 'Frame', n=36)
    for r,n in ((0,1),(9,6),(17.7,12)):
        for x,y in oval(r,n=n):
            disk((566+x,85+y,128.75), 3.25,1.2,'Throat',n=10)


def tube():
    # Nested seals, spun metal retaining lip and a continuous rolled CRT dome.
    cx,cy = -30,268
    assembly('Fascia')
    box((cx,cy,129), 1072, 462, 18, 'Throat', 37, 5)
    box((cx,cy,137), 1065, 455, 13, 'Frame', 33, 4)
    for sign in (-1,1):
        for y in (cy-208,cy+208):
            screw(cx+sign*511,y,143.5,.77)
    frame((cx,cy,151), 1041, 448, 28, 73, 16, 'Throat', 5)
    frame((cx,cy,161), 1036, 443, 15, 70, 14, 'Steel', 4)
    frame((cx,cy,168), 1028, 435, 3, 66, 2, 'Bare', .55)
    frame((cx,cy,155), 1010, 420, 25, 60, 9, 'Throat', 2)
    frame((cx,cy,166), 1003, 413, 6, 56.5, 4.5, 'Filament', 1.35)
    assembly('Glass', (cx,cy,167))
    # Corresponding rounded profiles keep the silhouette even at oblique angles.
    rings = []
    for d,edge in ((139,6),(148,0),(163,0),(167,2),(171,7),(174,15),
                   (176,26),(178.5,47),(180.5,76),(182,115),(183,162)):
        w,h = 1000-2*edge,410-2*edge
        r = min(h*.45,max(36,55-edge*.3))
        ring = []
        for j,(i,k) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            a = j*pi*.5
            for l in range(10):
                t = a+l*pi/20
                ring.append((cx+i*(w*.5-r)+r*cos(t),cy+k*(h*.5-r)+r*sin(t),d))
            for l in range(16):
                u,v = cos(a+pi*.5),sin(a+pi*.5)
                x = (w*.5-r)*i*(1-l/8 if j%2==0 else 1)
                y = (h*.5-r)*k*(1-l/8 if j%2 else 1)
                q = d + (1-(1-l/8)**2) * (.8 if j%2 else 1.65) if 149<d<182 else d
                ring.append((cx+x+r*u,cy+y+r*v,q))
        rings.append(ring)
    loft(rings, 'Glass')


def ribbon(path, width):
    """Mitered outlines for cast, backlit symbols."""
    p = [Vector(v) for v in path]
    n = [Vector((a.y-b.y,b.x-a.x)).normalized()
         for a,b in zip(p,p[1:])]
    first, last = [n[0]]+n, n+[n[-1]]
    shifts = [(a+b)*(.5*width/(1+a.dot(b))) for a,b in zip(first,last)]
    return [a+b for a,b in zip(p,shifts)] + [a-b for a,b in reversed(list(zip(p,shifts)))]


def icon(x, y, index):
    def path(poly,w=4,z=183.55):
        extrude((x,y,z), ribbon(poly,w), 2.2, 'Amber')

    def loop(poly,inner,dx=0,dy=0,z=183.55):
        loft([[(x+u+dx,y+v+dy,d) for u,v in edge]
              for edge,d in [(poly,z-1.1),(poly,z+1.1),(inner,z+1.1),(inner,z-1.1)]],
             'Amber',loop=True)

    def coin(dx,dy,h,z):
        loop(oval(17,6.6),oval(13.4,3.45),dx,dy,z=z)
        for i in range(h):
            path([(dx+17*cos(t*pi/12)-1.65*cos(t*pi/12),
                   dy-i*9.2-9.2-5.3*sin(t*pi/12)) for t in range(13)],
                 3.2,z)
        for sign in (-1,1):
            path([(dx+15.35*sign,dy),(dx+15.35*sign,dy-h*9.2)],3.2,z-.27)

    if index == 0:
        loop(rect(43,47,4.8),rect(35,39,1.3),dy=-3.5)
        loop(oval(6.4),oval(2.5),dy=22,z=183.86)
        for dy in (12,3,-6,-15):
            path([(-11,dy),(11,dy)],3.1)
    elif index == 1:
        path([(-31,22),(-22,22),(-12,-12),(25,-12)])
        path([(-19,15),(28,15),(22,-4),(-14,-4)],4,183.86)
        for dx in (-9,16):
            loop(oval(5.7,n=16),oval(2.35,n=16),dx,-21)
    elif index == 2:
        loop([(0,26),(27,14),(27,-14),(0,-27),(-27,-14),(-27,14)],
             [(0,22),(23,11.5),(23,-11.5),(0,-23),(-23,-11.5),(-23,11.5)])
        path([(-25,13),(0,1),(25,13)],3.6,183.86)
        path([(0,1),(0,-25)],3.6,183.17)
        path([(-12,18),(12,8)],3.4)
    elif index == 3:
        coin(11,17,3,183.36)
        # The front stack occludes the rear coins.
        extrude((x-13,y-11,184.1),rect(32,22,5),1.2,'Key')
        coin(-13,-3,2,185.1)
    elif index == 4:
        loop(rect(62,42,4.8),rect(54,34,1.2))
        path([(-28,18),(0,-2),(28,18)],4,183.86)
    else:
        pts = [(-26,0),(26,0)] if index == 5 else [(-26,-6),(23,-6),(23,23)]
        path(pts,5.6)
        dy = pts[0][1]
        path([(-10,dy+14),(-25,dy),(-10,dy-14)],5.5,183.88)


def keys():
    assembly('Fascia')
    for x,y,w,h in ((0,-26,1094,106),(-276,-190,560,185)):
        box((x,y,128), w,h,12,'Throat',17,3)
        box((x,y,134), w-6,h-6,11,'Frame',15,3)
    for x in (-530,530):
        screw(x,-54,139.5,.72)
    for y in (-265,-115):
        screw(-535,y,139.5,.72)
    for i,name in enumerate(('Key0','Key1','Key2','Key3','Key4','Back','Enter')):
        x,y,w,h = ((i-2)*208,-26,168,82) if i<5 else (-230+146*(i-5),-190,105,95)
        assembly('Fascia')
        if i>=5:
            box((x,y,142),w+32,h+31,15,'Steel',15,4)
        box((x,y,147),w+16,h+13,22,'Throat',13,4)
        assembly(name,(x,y,165))
        box((x,y,158),w-3,h-3,23,'Rubber',10,3)
        box((x,y,170),w,h,19,'Steel',10,3)
        box((x,y,175),w-4,h-4,16,'Crimson' if i==6 else 'Key',8,3,segments=3)
        icon(x,y+(3 if i<5 else 0),i)
        if i<5:
            box((x,y-34,183.3),115,3.3,1.7,'Selection',1.4)


def dial():
    assembly('Fascia')
    x,y = -422,-190
    for j in range(-6,7):
        a = pi*j/9
        box((x+89*sin(a),y+89*cos(a),140), 3.5 if j%3==0 else 2.4,
            18 if j%3==0 else 12, 1.6, 'Paper', angle=-a)
    disk((x,y,145), 73, 17, 'Throat', n=48, bevel=3)
    disk((x,y,151), 69, 13, 'Steel', n=48, bevel=3)
    assembly('Dial',(x,y,165))
    turn((x,y,165), [(-10,61),(-5,66),(1,67),(48,59),(55,55),(58,50)],'Throat',n=64)
    for j in range(28):
        a = pi*j/14
        loft([[(x+(r+v)*sin(a)+u*cos(a), y+(r+v)*cos(a)-u*sin(a), d)
               for u,v in rect(w,6,1.8,2)]
              for d,r,w in ((164,65,11),(166,67,11),(214,59,10),(217,56,8))], 'Key')
    disk((x,y,219), 55, 9,'Bare',n=56,bevel=2)
    disk((x,y,222), 52, 8,'Key',n=56,bevel=2.4)
    box((x,y+34,226.2), 5.4,25,1.4,'Pointer',1.8)


def printer():
    assembly('Fascia')
    x,y = 280,-190
    box((x,y,128),548,185,12,'Throat',19,3)
    frame((x,y,145),541,179,35,18,31,'Steel',5)
    frame((x,y,157),462,124,12,16,3,'Bare',1)
    box((x,y,136),455,123,18,'Throat',10,4)
    for dx in (-248,248):
        for dy in (-68,68):
            screw(x+dx,y+dy,162.5)
    for dx in (-210,210):
        disk((x+dx,y+3,140),38,25,'Bare','x',32,bevel=3)
        disk((x+dx*.95,y+3,140),40,6,'Rubber','x',32,bevel=1)
    # The typewriter feed drum has a diamond tread. Raised rhombi follow its arc.
    assembly('Roller',(x,y+3,140))
    disk((x,y+3,140),38,398,'Throat','x',40,bevel=2.5)
    for row in range(32):
        a = row*pi/16
        for col in range(20):
            cx = x-190+col*19+9.5*(row%2)
            loft([[(cx+dx,y+3+r*sin(a+da),140+r*cos(a+da))
                   for dx,da in ((-w,0),(0,-b),(w,0),(0,b))]
                  for w,b,r in ((9.45,.196,37.55),(8.25,.166,39.1))], 'Rubber')
    assembly('Fascia')
    # A sloping stamped blade, sharpened edge and individual tear-off teeth.
    extrude((x,0,0),[(148,-230),(168,-230),(183,-245),(182,-248),(148,-241)],
            429,'Bare',1,axis='x')
    for i in range(53):
        cx = x+(i-26)*8
        extrude((cx,-246,182),[(-3.98,0),(3.98,0),(0,-6)],1.5,'Paper')


def tray():
    assembly('Cabinet')
    box((0,-381,226),1318,368,42,'Frame',37,6,axis='y',segments=3)
    frame((0,-362,226),1311,361,5,34,3,'Bare',1,axis='y')
    # Contact scars are concentrated on the edge where the operator leans.
    for i in range(57):
        x = -610+i*21.7+rng.uniform(-4,4)
        w = rng.uniform(1,8)
        h = rng.uniform(.8,3)
        extrude((x,-367-rng.uniform(0,2),409.8),[(-w,.35),(-w*.32,h),
                (w,.2),(w*.6,-.8),(.02,-h)],1.15,'Bare' if i%4==0 else 'Steel')
    for x in (-557,557):
        box((x,-438,96),69,140,45,'Frame',6,4)
        screw(x,-483,118.5)
        extrude((x,0,0),[(109,-396),(339,-396),(108,-487)],35,'Steel',3,axis='x')
    box((0,-357,266),482,264,8,'Throat',12,2,axis='y')
    frame((0,-354,266),476,261,5,11,5,'Bare',1,axis='y')
    box((0,-354.5,266),464,248,5,'Leather',7,1.5,axis='y')
    frame((0,-352,266),447,234,1,7,1.7,'Steel',axis='y')
    # Bent return flanges at the sides of the completed ticket tray.
    box((-428,-357,270),334,247,8,'Throat',8,2,axis='y')
    box((-428,-352,270),321,241,5,'Steel',6,1.5,axis='y')
    box((-428,-308,155),314,85,7,'Frame',6,2)
    for x in (-586,-270):
        extrude((x,0,0),[(151,-357),(151,-265),(160,-265),(354,-305),
                         (384,-320),(389,-332),(389,-357)],9,'Steel',2,axis='x')
    assembly('Papers',(-428,-349,270))
    for i in range(7):
        box((-428+rng.randrange(-3,4),-349+i*1.35,274+rng.randrange(-6,6)),
            268,169,1.68,'Card' if i%2 else 'Paper',2,.33,axis='y',angle=rng.uniform(-.027,.027))


def stamps():
    for x,color,name,w in ((386,'Crimson','StampRed',112),(542,'Sage','StampGreen',126)):
        assembly('Cabinet')
        box((x,-358,271),w+31,151,6,'Steel',10,2,axis='y')
        box((x,-355,271),w+25,145,6,'Throat',8,2,axis='y')
        assembly(name,(x,-352,271))
        box((x,-348,271),w-6,78,8.6,'Rubber',4,1,axis='y')
        box((x,-329,271),w,82,31,'Bare',5,2,axis='y')
        box((x,-329,271),w+1.6,83.6,27,color,5,1.5,axis='y')
        turn((x,-314,271), [(0,27),(3,27),(5,25),(6,20),(10,19)],'Steel','y',32)
        if name == 'StampRed':
            turn((x,-314,271),[(4,23),(8,23),(13,20),(19,18),(26,19),(32,22),
                              (39,29),(45,33),(53,35),(60,34),(67,31),(74,25),
                              (79,18),(82,11),(83,4)],color,'y',36)
        else:
            turn((x,-314,271),[(4,22),(9,23),(14,19),(20,17),(33,17),(38,19),
                              (42,25),(54,26)],color,'y',32)
            turn((x,-253,271),[(-65,14),(-63,19),(-58,21),(58,21),(62,19),(65,14)],color,'x',32)
            for sign in (-1,1):
                disk((x+sign*63,-253,271),19,4.5,'Bare','x',26,bevel=1.6)


def enamel():
    # A seamless sample of finely hammered enamel with occasional worn flecks.
    noise = np.random.default_rng(207)
    size = 1024

    def field(n):
        a = noise.normal(size=(n,n))
        for axis in (0,1):
            p = np.arange(size)*n/size
            i,t = np.floor(p).astype(int),p%1
            t = t*t*(3-2*t)
            if axis == 0:
                t = t[:,None]
            a = a.take(i,axis=axis)*(1-t) + a.take((i+1)%n,axis=axis)*t
        return a

    grey = field(9)*.018 + field(73)*.021 + field(287)*.034 + field(740)*.048
    chip = np.clip((field(260)+field(848)*.5 - 2.18)*1.2,0,1)
    rgb = (0.841+grey[:,:,None]) + chip[:,:,None]*np.array([.30,.12,-.06])
    img = bpy.data.images.new('Enamel',width=size,height=size,alpha=False)
    img.colorspace_settings.name = 'sRGB'
    pixels = np.ones((size,size,4),dtype='f')
    pixels[:,:,:3] = rgb.clip(0,1)
    img.pixels.foreach_set(pixels.ravel())
    img.file_format = 'PNG'
    img.filepath_raw = str(DEST/'Enamel.png')
    img.save()


def build():
    cabinet()
    tube()
    keys()
    dial()
    printer()
    tray()
    stamps()
    for name,(pivot,b,slots) in assemblies.items():
        mesh = bpy.data.meshes.new(name)
        for m in slots:
            mesh.materials.append(materials[m])
        b.normal_update()
        for e in b.edges:
            e.smooth = e.calc_face_angle(0) < .83
        uv = b.loops.layers.uv.new('UVMap')
        for f in b.faces:
            axis = max(range(3), key=lambda i: abs(f.normal[i]))
            for l in f.loops:
                x,d,y = l.vert.co
                if name == 'Glass' and (axis == 1 or f.calc_center_median().y > -.004):
                    l[uv].uv = (.5-x, .5+y/.410)
                else:
                    u,v = [(d,y),(-x,y),(-x,d)][axis]
                    l[uv].uv = (u/.58+.5,v/.58+.5)
        b.to_mesh(mesh)
        b.free()
        mesh.update()
        obj = bpy.data.objects.new(name,mesh)
        scene.collection.objects.link(obj)
        obj.location = pivot
        bpy.context.view_layer.objects.active = obj
        if name != 'Glass':
            mod = obj.modifiers.new('Finish','WEIGHTED_NORMAL')
            mod.keep_sharp = True
            assert bpy.ops.object.modifier_apply(modifier=mod.name) == {'FINISHED'}
    bpy.context.view_layer.update()
    DEST.mkdir(parents=True,exist_ok=True)
    enamel()
    result = bpy.ops.export_scene.fbx(filepath=str(DEST/'Console.fbx'), object_types={'MESH'},
                                     axis_forward='-Z',axis_up='Y',apply_unit_scale=True,
                                     apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
                                     mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False)
    assert result == {'FINISHED'}
    print('Console:',len(assemblies),'assemblies,',sum(len(o.data.loop_triangles) for o in scene.objects),'tris')


if __name__ == '__main__':
    build()
