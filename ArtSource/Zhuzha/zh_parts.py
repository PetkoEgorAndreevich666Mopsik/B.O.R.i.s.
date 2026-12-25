"""Geometry for Zhuzha. Same construction coordinates and rigid parts as Bob.
Lengths are in mm, +X is the robot's left, Y up, nose towards -Z.
"""
from math import *
import math
import bpy
import bmesh
from mathutils import Vector

palette = dict(Teal='327672', Pine='18504F', Dark='103334', Yellow='FFB214',
               Honey='DC7912', Cream='FFE8B6', Brass='C68A40', Gold='F1BD67',
               Bronze='895425', Steel='ADAAA1', Glass='101F27', Eye='39F3EE',
               Rubber='292830', Iron='434349', Shadow='11181B', Straw='E6B473',
               StrawLight='FFDC9E', StrawDark='BD854C', Clear='8DD4D3',
               Line='77D8DC', Orange='D46021', Sand='E4A358', Paper='F5DAB0')
parts, parents, pivots, materials = {}, {}, {}, {}
active = None


def init_materials():
    for name, value in palette.items():
        mat = materials[name] = bpy.data.materials.new('Zhuzha_' + name)
        rgb = [int(value[k:k+2],16)/255 for k in (0,2,4)]
        mat.diffuse_color = (*[((c+.055)/1.055)**2.4 for c in rgb], .22 if name=='Clear' else 1)
        if not mat.node_tree:
            mat.use_nodes = True
        bs = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        bs.inputs['Base Color'].default_value = mat.diffuse_color
        bs.inputs['Alpha'].default_value = mat.diffuse_color[3]
        metal = name in ('Brass','Gold','Bronze','Steel','Iron')
        matte = name in ('Rubber','Shadow','Paper','Sand') or name.startswith('Straw')
        enamel = name in ('Teal','Pine','Honey','Yellow','Cream')
        bs.inputs['Metallic'].default_value = .71 if metal else .06
        bs.inputs['Roughness'].default_value = .64 if matte else .16 if name in ('Glass','Clear') else .31
        bs.inputs['Coat Weight'].default_value = .25 if enamel else 0
        if name == 'Eye':
            bs.inputs['Emission Color'].default_value = mat.diffuse_color
            bs.inputs['Emission Strength'].default_value = 2.2
        if name == 'Clear':
            mat.surface_render_method = 'BLENDED'
        mat.metallic = bs.inputs['Metallic'].default_value
        mat.roughness = bs.inputs['Roughness'].default_value


def point(p):
    x,y,z = p
    return Vector((-x,-z,y))*.001


def part(name, pivot=(0,0,0), parent='Hull'):
    global active
    if name in parts:
        raise ValueError(name)
    active = name
    parts[name] = []
    parents[name] = parent
    pivots[name] = point(pivot)


def shape(verts, faces, color, bevel=0):
    mesh = bpy.data.meshes.new(active)
    mesh.from_pydata([point(p) for p in verts], [], faces)
    mesh.materials.append(materials[color])
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        edges = [e for e in bm.edges if e.calc_face_angle(0) > .62]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel*.001, segments=2,
                        clamp_overlap=True, profile=.5, affect='EDGES')
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = e.calc_face_angle(0) < .88
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts)>4])
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    parts[active].append(mesh)


def sweep(rings, color, bevel=0, closed=False):
    n, m = len(rings[0]), len(rings)
    faces = []
    for j in range(m if closed else m-1):
        for i in range(n):
            k,a,b = (i+1)%n, j*n, ((j+1)%m)*n
            faces.append([a+i,a+k,b+k,b+i])
    if not closed:
        faces.extend([list(range(n)), list(range(n*(m-1),n*m))])
    shape([p for ring in rings for p in ring], faces, color, bevel)


def outline(poly, z0, z1, color, bevel=0):
    sweep([[(x,y,z) for x,y in poly] for z in (z0,z1)],color,bevel)


def rect(x,y,w,h,r=0,n=6):
    if not r:
        return [(x+w*i/2,y+h*j/2) for i,j in ((1,1),(-1,1),(-1,-1),(1,-1))]
    return [(x+i*(w*.5-r)+r*cos((a+k/n)*pi*.5), y+j*(h*.5-r)+r*sin((a+k/n)*pi*.5))
            for a,(i,j) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))) for k in range(n+1)]


def box(p, size, color, bevel=0, radius=0):
    x,y,z = p
    w,h,d = size
    outline(rect(x,y,w,h,radius),z-d/2,z+d/2,color,bevel)


def angles(n):
    return [2*pi*i/n for i in range(n)]


def lathe(p,axis,profile,color,closed=False,n=36):
    c,axis = Vector(p),Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    sweep([[c+axis*t+(u*cos(a)+v*sin(a))*r for a in angles(n)]
           for t,r in profile],color,closed=closed)


def cyl(p,axis,radius,length,color,bevel=0,n=24):
    c,axis = Vector(p),Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    sweep([[c+axis*t+(u*cos(a)+v*sin(a))*radius for a in angles(n)]
           for t in (-length*.5,length*.5)],color,bevel)


def rod(a,b,r,color,bevel=0,n=16):
    v,w = Vector(a),Vector(b)
    cyl((v+w)*.5,w-v,r,(w-v).length,color,bevel,n)


def curve(points,r,color,n=10):
    pts = list(map(Vector,points))
    axis = (pts[1]-pts[0]).normalized()
    u = axis.orthogonal().normalized()
    rings = []
    for i,p in enumerate(pts):
        tangent = (pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized()
        u = axis.rotation_difference(tangent)@u
        axis,v = tangent,tangent.cross(u)
        rings.append([p+r*(u*cos(a)+v*sin(a)) for a in angles(n)])
    sweep(rings,color)


X,Y,Z = (1,0,0),(0,1,0),(0,0,1)


def sp(v,p=.75):
    return math.copysign(abs(v)**p,v)


def oval(p,r,color,power=1,n=24,m=12):
    x,y,z = p
    w,h,d = r
    sweep([[(x+w*sp(cos(b)*cos(a),power),y+h*sp(sin(b),power),z+d*sp(cos(b)*sin(a),power))
            for a in angles(n)] for b in [pi*(i/m-.5)*.986 for i in range(m+1)]],color)
