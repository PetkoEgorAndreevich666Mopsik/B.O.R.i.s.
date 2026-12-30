"""MSh-21 service lighting and return air grille. Blender -b --factory-startup -P ceiling.py
Metres in the cabin's frame. The UV cells use the shared C07Freight finish atlas.
"""
from math import sin,cos,pi,tau
from pathlib import Path
import bpy,bmesh
from mathutils import Vector,Matrix

bpy.ops.wm.read_factory_settings(use_empty=True)
out=Path(__file__).resolve().parents[2]/"Assets/_Project/Resources/C07Freight"
mesh=bmesh.new()
iron,black,alloy,trim,rubber,lens=1,0,10,7,2,22
pieces=[]
def skin(cell,profiles,bevel=0):
    rings=[[mesh.verts.new((-x,-z,y)) for x,y,z in loop] for loop in profiles]
    faces=[mesh.faces.new(loop) for loop in (rings[0],rings[-1])]
    for a,b in zip(rings,rings[1:]):
        for j in range(len(a)):
            faces.append(mesh.faces.new([a[j-1],a[j],b[j],b[j-1]]))
    for f in faces:f.material_index=len(pieces)
    pieces.append(cell)
    bmesh.ops.recalc_face_normals(mesh,faces=faces)
    if bevel:
        es={e for f in faces for e in f.edges if e.calc_face_angle()>.57}
        bmesh.ops.bevel(mesh,geom=list(es),offset=bevel,segments=1,affect='EDGES',
                         material=len(pieces)-1,clamp_overlap=True)
def plate(cell,c,dim,r=.0,b=.0,tilt=0):
    w,h,d=dim
    def loop(y):
        for i in range(4):
            for j in range(7 if r else 1):
                a=(i+j/6)*pi/2
                x=(w/2-r)*(1 if i in (0,3) else -1)+r*cos(a)
                z=(d/2-r)*(1 if i<2 else -1)+r*sin(a)
                yield Vector(c)+Matrix.Rotation(tilt,3,'X')@Vector((x,y,z))
    skin(cell,[loop(-h/2),loop(h/2)],b)
def tube(cell,pts,r,n=8):
    pts=list(map(Vector,pts))
    out=[]
    for j,c in enumerate(pts):
        t=(pts[min(len(pts)-1,j+1)]-pts[max(0,j-1)]).normalized()
        u=t.orthogonal().normalized() if j==0 else (u-t*u.dot(t)).normalized()
        v=u.cross(t)
        out.append([c+(cos(tau*k/n)*u+sin(tau*k/n)*v)*r for k in range(n)])
    skin(cell,out)
def fastener(x,y,z,r=.011):
    for mat,h,d,n in [(black,0,1.38,12),(alloy,.003,1,6)]:
        tube(mat,[(x,y-h,z),(x,y-h-.0035*d,z)],r*d,n)
    plate(black,(x,y-.0066,z),(1.36*r,.0007,.0022))

def lamp(x,z):
    # Rolled flange, gasket, retainer, ribbed opal diffuser and welded guard.
    for m,y,w,h,d,rad in [
        (iron,2.766,.985,.086,.456,.197),
        (trim,2.717,.945,.018,.408,.181),
        (rubber,2.704,.908,.012,.379,.163),
        (alloy,2.691,.887,.017,.352,.151),
        (lens,2.67,.834,.032,.317,.145),
        (lens,2.647,.815,.019,.297,.14)]:
        plate(m,(x,y,z),(w,h,d),rad,.003)
    for i in range(-4,5):
        u=i*.096
        reach=[.193,.193,.193,.184,.144][abs(i)]
        pts=[(x+u,2.73,z-reach)]
        for side in [-1,1]:
            for k in range(5):
                a=(k if side<0 else 4-k)*pi/8
                pts.append((x+u,2.658-.045*sin(a),z+side*(reach-.045+.045*cos(a))))
        tube(iron,pts+[(x+u,2.73,z+reach)],.0068)
    for row in [-1,0,1]:
        length=.465-.035*abs(row)
        v=z+row*.086
        tube(iron,[(x+s*u,y,v) for s in [-1,1] for u,y in
             ([(length,2.732),(length,2.65),(length-.01,2.622),(length-.047,2.6)] if s<0 else
              [(length-.047,2.6),(length-.01,2.622),(length,2.65),(length,2.732)])],.0075)
    for s in (-1,1):
        for i in (-1,1):
            plate(iron,(x+.263*s,2.727,z+.201*i),(.074,.033,.047),.009,.002)
            fastener(x+.263*s,2.710,z+.205*i)
        plate(iron,(x+s*.463,2.724,z),(.036,.049,.084),.011,.003)
        fastener(x+s*.465,2.699,z)

for i in range(5):
    z=.648-i*.91
    plate(iron,(0,2.773,z),(4.118,.074,.068),0,.004)
    for s in (-1,1):
        fastener(.904*s,2.736,z,.016)

for s in (-1,1):
    lamp(1.404*s,.046)
    # Conduit to a junction box on the same side of the longitudinal channel.
    plate(iron,(1.404*s,2.778,-.477),(.175,.068,.125),.025,.004)
    plate(trim,(1.404*s,2.74,-.477),(.154,.011,.107),.017,.002)
    for dz in (-.51,-.441):
        fastener(1.459*s,2.734,dz,.006)
    tube(iron,[(1.404*s,2.772,-.426),(1.404*s,2.772,-.178)],.015,12)
    for dz in (-.407,-.194):
        tube(trim,[(1.404*s,2.772,dz-.014),(1.404*s,2.772,dz+.014)],.023,8)
    tube(iron,[(1.487*s,2.778,-.477),(2.011*s,2.778,-.477)],.014)
    for x in (1.515,1.927):
        plate(iron,(x*s,2.785,-.477),(.025,.056,.045),.004)
    for z in (.648,-.262,-1.172,-2.082):
        # Gussets bolt each transverse to the side frame.
        plate(iron,(s*1.887,2.732,z),(.273,.022,.157),.015,.003)
        for xx in (1.78,1.867,1.965):
            fastener(xx*s,2.721,z,.014)

plate(iron,(0,2.721,.134),(.944,.074,.698),.039,.004)
plate(trim,(0,2.68,.134),(.902,.013,.656),.028,.003)
plate(black,(0,2.668,.134),(.875,.016,.624),.02,.002)
for s in (-1,1):
    plate(iron,(0,2.646,.134+s*.298),(.852,.037,.033),.008,.003)
    plate(iron,(s*.417,2.646,.134),(.026,.037,.568),.006,.003)
    for i in (-1,1):
        fastener(s*.449,2.684,.134+i*.321)
for i in range(-4,5):
    plate(iron,(0,2.638,.134+i*.061),(.815,.012,.058),0,.002,.59)
    plate(trim,(0,2.621,.157+i*.061),(.789,.006,.007),0,.001)

bmesh.ops.triangulate(mesh,faces=list(mesh.faces))
mesh.normal_update()
assert all(e.is_manifold and e.is_contiguous for e in mesh.edges)
assert min(f.calc_area() for f in mesh.faces)>1e-11
uv=mesh.loops.layers.uv.new('Foundry')
for f in mesh.faces:
    cell=pieces[f.material_index]; f.material_index=0
    axis=max(range(3),key=lambda i:abs(f.normal[i]))
    for l in f.loops:
        i,j,k=l.vert.co
        a,b=((-j,k-2.7),(-i*.204,k-2.7),(-i*.204,-j*.116))[axis]
        if axis==0:a*=.116
        l[uv].uv=((cell%8+.5+a)/8,(cell//8+.5+b)/8)
data=bpy.data.meshes.new("Canopy")
mesh.to_mesh(data);mesh.free();data.update()
assert not data.validate(verbose=True)
fixture=bpy.data.objects.new("Canopy",data)
bpy.context.collection.objects.link(fixture)
print("Canopy",len(data.polygons),"triangles",len(pieces),"pieces")
bpy.ops.export_scene.fbx(filepath=str(out/"Canopy.fbx"),object_types={'MESH'},
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    use_space_transform=True,bake_space_transform=True,mesh_smooth_type='FACE',
    use_custom_props=False,add_leaf_bones=False,bake_anim=False)
