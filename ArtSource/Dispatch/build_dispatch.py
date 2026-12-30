"""Rebuild C07Dispatch/Post.fbx in Blender 5.3 with -b --factory-startup -P this_script.
Coordinates in mm in the entry hall, positive depth toward the lift.
Uses the workshop's fitting tools and finish conventions from C07Console.
"""
from pathlib import Path
from math import pi, cos, sin, radians, sqrt
import sys
import bpy
import bmesh
from mathutils import Vector

HERE = Path(__file__).resolve()
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parents[1] / 'C07Console'))
sys.path.insert(0, str(HERE.parent))
from cabinet import make_board
import build_console as kit
from build_console import assembly, box, disk, frame, extrude, loft, turn, oval, rect, pigment, screw
OUT = HERE.parents[2]/'Assets/_Project/Resources/C07Dispatch'
pigment('Rail', '514E4D', 36, 45)
pigment('Slate', '373536', 21, 39)
pigment('Nickel', 'AC9882', 64, 60)
pigment('Iron', '675B52', 56, 45)
pigment('Seal', '241F1D', 0, 24)
pigment('Hide', '78412A', 2, 39)
pigment('Welt', 'AC6F47', 0, 28)
pigment('Oak', '916441', 0, 38)
pigment('Wall', '786F65', 0, 22)
pigment('Ochre', 'E8A22E', 20, 48)
pigment('Ice', '799897', 5, 84)
pigment('Cream', 'EAD4B2', 0, 33)
pigment('Porcelain', 'C0BEBB', 0, 38)
pigment('Ink', '241E1D', 7, 25)
pigment('Signal', 'C43B22', 16, 42)
pigment('Blue', '305C78', 2, 29)
pigment('Buff', 'C7A35A', 2, 32)
pigment('Light', 'FFE7C7', 0, 32, 2.2)
# Place individual sections without baking their tilt into their hinge transform.
def section(name, pivot, angle=0):
    x,y,d = pivot
    c,s = cos(angle),sin(angle)
    def point(p):
        u,v,w = p
        return Vector((-(x+c*u-s*w), d+s*u+c*w, y+v))*.001
    kit.point = point
    assembly(name)

def bar(a,b,r,material,n=10,r2=None):
    a,b = Vector(a),Vector(b)
    w=(b-a).normalized()
    u=w.orthogonal().normalized()
    v=w.cross(u)
    loft([[p+(u*x+v*y)*radius for x,y in oval(1,n=n)] for p,radius in ((a,r),(b,r2 or r))], material)

def pipe(points,r,material,n=8):
    path=[Vector(p) for p in points]
    rows=[]
    for i,p in enumerate(path):
        w=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
        if not i: u=w.orthogonal().normalized()
        v=w.cross(u).normalized()
        u=v.cross(w)
        rows.append([p+u*x+v*y for x,y in oval(r,n=n)])
    loft(rows,material)

def girder(center,w,h,t,m='Rail',bevel=3):
    box(center,w,h,t,m,0,bevel,segments=1)

def bolt(x,y,d,s=1):
    disk((x,y,d),9*s,4,'Iron',n=10)
    disk((x,y,d+3*s),6.5*s,6*s,'Nickel',n=6,bevel=.6)

def wall(name,origin,length,angle,front=False,side=False,hatch=False):
    section(name,origin,angle)
    h=2910
    cap=2260
    # Transom and pressed kick panels.
    girder((0,2585,0),length-14,637,40,'Slate')
    girder((0,cap,0),length,70,77)
    girder((0,h,0),length,78,94)
    girder((0,2830,24),length-5,12,31,'Iron',1.7)
    segments = [(-885,885)] if side else [(-length/2,length/2)]
    if side: segments = [(-length/2,-385),(695,length/2)]
    for l,r in segments:
        w=r-l
        x=(l+r)/2
        if w<22: continue
        girder((x,505,0),w-16,985,40,'Slate')
        for y in (62,976): girder((x,y,0),w,69,73)
        # Narrow rebates carry separate glass panes and rubber gaskets.
        for y in (1021,2214):
            girder((x,y,6),w,19,51,'Iron',1)
            girder((x,y+(-1 if y>1200 else 1)*12,1),w,8,21,'Seal',.8)
        for dx in (l+39,r-39):
            girder((dx,1617,0),13,1180,48,'Iron',1)
            for j in range(4):
                bolt(dx,1134+319*j,24,.6)
        if front:
            # Two butt-glazed panes are bedded on either side of the mullion.
            girder((0,1617,0),45,1180,54)
            for edge in (-25,25):
                girder((edge,1617,-3),5,1165,16,'Seal',.8)
            for s in (-1,1):
                girder((s*(w/4-9),1617,-3),w/2-76,1166,8,'Ice',1)
                for j in range(5):
                    bolt(s*17,1133+243*j,27,.59)
        if hatch:
            girder((0,1517,0),w-46,32,54)
            girder((0,1865,0),w-89,660,9,'Ice',1)
            for sign in (-1,1):
                girder((sign*345,1267,0),98,457,8,'Ice',1)
                girder((sign*295,1265,0),23,460,46)
                for side in (-1,1):
                    cx=sign*204+side*26
                    disk((cx,1488,0),10,20,'Nickel',axis='x',n=18,bevel=1)
                    girder((cx,1500,0),17,26,9,'Iron',1)
        elif not front:
            girder((x,1617,-3),w-84,1166,8,'Ice',1)
        # Return lips on the pressed steel infill and continuous glazing beads.
        for side_sign in (-1,1):
            for height in (114,928):
                girder((x,height,side_sign*22),w-85,8,6,'Iron',.9)
            for xx in (l+36,r-36):
                girder((xx,521,side_sign*22),9,822,6,'Iron',1)
        if front:
            for j in range(1,8):
                px=l+j*w/8
                for y,d in ((62,37),(976,37),(2260,39),(2910,47)):
                    bolt(px,y,d,.79)
            for sign in (-1,1):
                girder((sign*(length/2-75),2579,22),32,531,12,'Rail',2)
        for i in (l+69,r-69):
            for y in (62,976,2260,2910): bolt(i,y,38 if y<2900 else 48)
    # Bolted gusset at each top corner.
    for k in [-1,1]:
        ex=k*(length/2-32)
        extrude((ex,2857,45),[(0,0),(-k*140,0),(0,-140)],8,'Rail',1.4)
        bolt(ex-k*69,2838,50,.86)
        bolt(ex-k*12,2792,50,.86)

def build_frame():
    section('Structure',(0,0,0))
    girder((-5055,1470,1519),86,2938,2600,'Wall',6)
    extrude((0,2968,0),[(-5090,225),(-1144,225),(-1144,2177),(-1784,2818),(-5090,2818)],80,'Slate',4,axis='y')
    for x,d in ((-5007,2780),(-1800,2780),(-1180,2160),(-1180,250),(-1180,1615),(-1180,535)):
        girder((x,1465,d),64,2930,64)
        for y in (30,2255,2880):
            girder((x,y,d),74,43,74,'Iron',2)
    section('Luminaire',(-3200,2926,1440))
    box((0,-21,0),895,232,47,'Rail',77,5,axis='y')
    box((0,-57,0),822,176,84,'Light',72,33,axis='y')
    frame((0,-46,0),866,204,24,84,14,'Nickel',3,axis='y')
    for i in range(-3,4):
        pipe([(i*99,-50,-92),(i*99,-92,-77),(i*99,-106,-44),(i*99,-106,44),(i*99,-92,77),(i*99,-50,92)],4,'Iron')
    bar((-406,-105,0),(406,-105,0),4,'Iron')
    wall('Facade',(-3400,0,2780),3200,0,front=True)
    wall('Splay',(-1490,0,2470),620*sqrt(2),-pi/4,hatch=True)
    wall('Side',(-1180,0,1230),1930,-pi/2,side=True)
    section('Structure',(0,0,0))
    # Door opens away from the counter. The hinge pin is on the corridor side.
    section('Door',(-1119,0,535),-pi/2)
    for x in (-994,-85): girder((x,1108,-55),84,2180,54)
    girder((-539,69,-55),825,103,54)
    girder((-539,2155,-55),825,98,54)
    girder((-539,885,-55),825,80,54)
    girder((-539,497,-55),825,702,24,'Slate',4)
    girder((-539,1514,-55),825,1175,10,'Ice',1)
    for side in (-1,1):
        for y in (134,831,940,2088): girder((-539,y,-55+side*14),824,24,22,'Iron',1)
        for x in (-940,-135): girder((x,1514,-55+side*14),27,1140,22,'Iron',1)
        box((-1006,1090,-55+side*32),50,191,16,'Iron',15,3)
    for xx in (-994,-85):
        for yy in (68,886,2155):
            for v in (-1,1):
                disk((xx,yy,-55+v*29),7,5,'Iron',n=8,bevel=1)
    # Pin outside the jamb. Only the middle knuckle turns with the door.
    for y in (187,1080,2020):
        section('Door',(-1119,0,535),-pi/2)
        disk((0,y,0),13,58,'Iron',axis='y',bevel=2)
        girder((-39,y,-10),70,43,12,'Nickel',1)
        girder((-67,y,-22),19,43,14,'Iron',1)
        section('Structure',(-1119,0,535),-pi/2)
        for sign in (-1,1):
            disk((0,y+sign*45,0),14,28,'Nickel','y',bevel=1.5)
            girder((14,y+sign*45,-19),16,21,29,'Rail',1)
    section('Lever',(-1119,0,535),-pi/2)
    for side in (-1,1):
        disk((-1006,1110,-55+side*62),19,51,'Nickel',bevel=3)
        box((-936,1110,-55+side*88),171,33,32,'Nickel',14,5)
    section('Hatch',(-1490,1488,2470),-pi/4)
    frame((0,-229,0),558,433,16,9,24,'Iron',2)
    for sign in (-1,1):
        disk((sign*204,0,0),9.5,29,'Iron',axis='x',n=18,bevel=1)
        girder((sign*204,-11,0),24,12,10,'Iron',1)
    girder((0,-229,0),515,391,6,'Ice',1)
    for side in (-1,1): turn((0,-401,0), [(side*z,r) for z,r in ((2,18),(17,20),(20,13),(34,14),(36,21),(49,23),(54,17),(57,10))],'Nickel',n=18)
    section('Tray',(-1490,0,2470),-pi/4)
    girder((0,1017,0),586,12,77,'Seal')
    # Three-piece steel spill tray sits below the swing path.
    girder((0,982,4),632,21,301,'Iron')
    for sign in (-1,1):
        girder((sign*306,999,4),15,22,299,'Nickel')
        for k in (-1,1): girder((sign*195,995,4+k*145),209,12,9,'Nickel',1)

def clock():
    x,y,z=-3400,2576,2800
    section('Time',(x,y,z))
    disk((0,0,55),8,31,'Iron',n=12)
    turn((0,0,0),[(0,231),(20,243),(77,240),(86,230),(86,218),(52,215),(39,215),(39,192),(0,192)],'Rail',n=64,loop=True)
    turn((0,0,0),[(72,240),(77,243),(79,243),(85,236),(83,234)],'Nickel',n=64,loop=True)
    disk((0,0,41),217,13,'Cream',n=64)
    for i in range(60):
        a=i*pi/30
        box((192*sin(a),192*cos(a),49),8 if i%5==0 else 3.7,26 if i%5==0 else 12,2,'Ink',angle=-a)
    # Rounded, continuous factory numerals. The pairs at 10, 11 and 12
    # share the same optical centre as the single-digit hours.
    glyphs=(
        [(-8,9),(-5,15),(0,17),(5,15),(8,9),(8,-9),(5,-15),(0,-17),(-5,-15),(-8,-9),(-8,9)],
        [(-6,11),(0,17),(0,-17)],
        [(-8,10),(-5,15),(0,17),(6,14),(8,8),(6,3),(-8,-15),(-8,-17),(8,-17)],
        [(-8,16),(7,16),(-2,2),(4,2),(8,-3),(8,-11),(4,-16),(-3,-17),(-8,-13)],
        [(5,-17),(5,17),(-9,-6),(10,-6)],
        [(7,16),(-7,16),(-7,1),(-2,4),(5,3),(8,-3),(8,-10),(5,-15),(0,-17),(-6,-15),(-8,-11)],
        [(6,15),(1,17),(-5,13),(-8,5),(-8,-10),(-5,-15),(0,-17),(5,-15),(8,-10),(8,-4),(4,1),(-2,2),(-8,-3)],
        [(-8,16),(8,16),(-5,-17)],
        [(0,0),(-7,5),(-7,12),(-3,16),(3,16),(7,12),(7,5),(0,0),(-8,-5),(-8,-12),(-3,-17),(3,-17),(8,-12),(8,-5),(0,0)],
        [(8,3),(2,-2),(-4,-1),(-8,4),(-8,10),(-5,15),(0,17),(5,15),(8,10),(8,-5),(5,-13),(-1,-17),(-6,-15)])
    for i in range(1,13):
        a=i*pi/6
        for j,digit in enumerate(str(i)):
            px=150*sin(a)+26*(j-(len(str(i))-1)*.5)
            py=150*cos(a)
            stroke=[(px+dx,py+dy,48) for dx,dy in glyphs[int(digit)]]
            for start,end in zip(stroke,stroke[1:]):
                bar(start,end,2.3,'Ink',8)
    for name,d,s,w in [('Hours',55,130,16),('Minutes',61,180,11)]:
        section(name,(x,y,z+d))
        extrude((0,0,0),[(-w*.5,-30),(w*.5,-30),(w*.48,s*.8),(0,s),(-w*.48,s*.8)],4,'Ink',.8)
    section('Time',(x,y,z))
    disk((0,0,67),17,13,'Ink',bevel=2)
    disk((0,0,76),9,9,'Nickel',bevel=1)
    turn((0,0,0),[(82,218),(85,218),(93,130),(96,30)],'Ice',n=64)

def interior():
    section('Furniture',(0,0,0))
    extrude((0,791,0),[(-5008,2188),(-2170,2188),(-1715,1790),(-1222,1790),(-1214,2126),(-1815,2743),(-5008,2743)],54,'Oak',9,axis='y',segments=3)
    girder((-3466,897,2700),3026,165,41,'Oak')
    girder((-3466,987,2640),3041,29,192,'Oak')
    girder((-1263,897,1938),29,166,290,'Oak')
    girder((-1322,987,1938),203,29,290,'Oak')
    girder((-1906,382,2300),47,764,368,'Rail')
    girder((-3310,718,2420),2700,87,48,'Rail')
    girder((-3310,745,2200),2720,27,16,'Iron')
    for x in (-3100,-2250):
        girder((x,680,2569),42,46,287,'Rail')
        bar((x,460,2715),(x,668,2450),17,'Iron',6)
        girder((x,487,2721),75,149,26,'Rail')
    girder((-4996,49,1485),32,92,2506,'Rail')
    girder((-4994,99,1485),36,9,2508,'Iron',1.5)
    girder((-1249,382,1950),47,764,307,'Rail')
    girder((-4716,405,2478),525,716,507,'Rail')
    girder((-4716,41,2420),491,68,510,'Seal')
    for y,h in ((612,128),(460,152),(219,312),(717,72)):
        girder((-4716,y,2212),493,h-5,26,'Slate')
        if h<90: continue
        frame((-4716,y+12,2197),132,46,8,7,6,'Iron',1)
        bar((-4774,y+25,2170),(-4658,y+25,2170),7,'Nickel')
        for x in (-4774,-4658): disk((x,y+25,2184),9,30,'Iron',n=12)
    # The cord ends in a recessed socket under the raised counter shelf.
    box((-4665,861,2665),94,72,29,'Iron',9,2)
    disk((-4665,861,2646),28,14,'Seal',bevel=1)
    disk((-4665,861,2631),21,24,'Ink',bevel=1.3)
    # Fluted oxhide with rolled seam, small caster wheels.
    section('Chair',(-3925,0,1770),radians(16))
    turn((0,0,0),[(54,35),(112,52),(182,50),(186,28),(335,31),(340,91),(369,116)],'Iron','y',24)
    for i in range(5):
        a=i*2*pi/5
        p,q=cos(a),sin(a)
        bar((23*p,142,23*q),(348*p,100,348*q),32,'Rail',6,22)
        disk((348*p,89,348*q),21,82,'Nickel',axis='y',n=12)
        for sign in (-1,1):
            bar((348*p-sign*4*q,43,348*q+sign*4*p),(348*p-sign*30*q,43,348*q+sign*30*p),43,'Seal',14)
            bar((348*p-sign*29*q,43,348*q+sign*29*p),(348*p-sign*33*q,43,348*q+sign*33*p),15,'Iron',12)
    for j in range(-3,4):
        box((74*j,436+2*j*j,10),76,520,149,'Hide',30,18,axis='y',segments=3)
        loft([[(74*j+u,y,d+v+j*j*4) for u,v in rect(78,thick,23,n=3)] for y,d,thick in
              [(440,-211,87),(525,-234,108),(685,-268,129),(918,-321,95),(972,-331,78),(986,-331,50)]],'Hide',6)
        if j<3:
            top=497+2*min(j*j,(j+1)**2)
            bar((74*j+37,top,-151),(74*j+37,top,239),2.2,'Welt',6)
    for sign in (-1,1):
        x=sign*287
        pipe([(197*sign,367,147),(x-sign*17,375,147),(x,395,147),(x,635,129),(x,661,99),(x,661,-196),(x,634,-219),(x,447,-219),(x-sign*87,373,-188)],15,'Iron',10)
        box((x,693,-33),78,396,54,'Hide',29,17,axis='y')
    section('Lamp',(-4590,818,2358))
    turn((0,0,0),[(0,104),(6,110),(24,108),(34,94),(36,66),(39,28),(66,26)],'Rail','y',32)
    disk((0,11,0),111,5,'Nickel','y',32)
    points=[(0,80,0),(-105,331,8),(127,524,6)]
    for a,b in zip(points,points[1:]):
        for i in (-12,12):
            bar((a[0]+i,a[1],a[2]),(b[0]+i,b[1],b[2]),9,'Iron',8)
    for p in points:
        disk(p,30,47,'Rail',n=20,bevel=3)
        disk(p,16,55,'Nickel',n=16,bevel=2)
        disk(p,8,59,'Iron',n=6)
    # Rolled rim and conical shell, luminous face is unpowered at entry.
    axis=Vector((.52,-.78,-.35)).normalized()
    u = axis.orthogonal().normalized()
    v = u.cross(axis)
    def bell(profile,m,loop=False):
        loft([[Vector(points[2])+axis*h+u*x+v*y for x,y in oval(r,n=30)] for h,r in profile],m,loop=loop)
    bell([(-30,22),(-23,32),(32,35),(46,65),(92,94),(153,115),(158,115),(158,111),(150,110),(95,89),(44,53),(22,27)],'Ochre',True)
    bell([(148,112),(150,119),(159,119),(161,110)],'Iron',True)
    bell([(5,21),(78,21),(103,35),(128,26),(136,7)],'Cream')
    pipe([(-100,14,0),(-139,6,34),(-188,5,116),(-177,5,190),(-142,5,236),
          (-124,10,249),(-103,28,252),(-82,42,250),(-75,43,261)],4,'Seal',6)

def patina(scene):
    """Local cavity bake. Keep moving leaves out of other pieces' shadows."""
    from mathutils.bvhtree import BVHTree
    import numpy as np
    # One opaque submesh per assembly plus one for glass, independent of colour.
    # The .blend keeps the source materials for inspection.
    types = {'Wall':1, 'Oak':2, 'Hide':3, 'Cream':4, 'Light':5,
             'Black':6, 'Porcelain':7, 'Ice':8, 'Rail':9, 'Slate':9}
    hemi=[]
    for i in range(16):
        t=(i+.5)/16
        hemi.append((sqrt(t)*cos(i*2.39996),sqrt(t)*sin(i*2.39996),sqrt(1-t)))
    for ob in scene.objects:
        mesh=ob.data
        materials=list(mesh.materials)
        kinds=[m.name.split('_')[1] for m in materials]
        shadow=BVHTree.FromPolygons([v.co for v in mesh.vertices],
            [f.vertices[:] for f in mesh.polygons if kinds[f.material_index]!='Ice'])
        cache={}
        def shade(v):
            if v.index not in cache:
                n=v.normal
                tangent=n.orthogonal().normalized()
                side=n.cross(tangent)
                origin=v.co+n*.00028
                occ=0
                for a,b,c in hemi:
                    t=shadow.ray_cast(origin,tangent*a+side*b+n*c,.16)[3]
                    if t is not None: occ+=(1-t/.16)**2
                cache[v.index]=1-.78*occ/len(hemi)
            return cache[v.index]
        style=mesh.uv_layers.new(name='Stock')
        tint=mesh.color_attributes.new(name='Enamel',type='FLOAT_COLOR',domain='CORNER')
        rgba=np.empty((len(mesh.loops),4),dtype=np.float32)
        data=np.empty((len(mesh.loops),2),dtype=np.float32)
        slots=[]
        for f in mesh.polygons:
            m=materials[f.material_index]
            k=kinds[f.material_index]
            # Specularity is authored with the Blender pigments.
            kind=types.get(k,0)
            if ob.name=='Time' and k=='Cream': kind=10
            if ob.name=='Lever': kind=11
            for i in f.loop_indices:
                rgba[i]=(*m.diffuse_color[:3],shade(mesh.vertices[mesh.loops[i].vertex_index]))
                data[i]=(kind,int(m.name.split('_')[3])*.01)
            slots.append(int(k=='Ice'))
        mesh.uv_layers['Stock'].data.foreach_set('uv',data.ravel())
        tint.data.foreach_set('color',rgba.ravel())
        mesh.materials.clear()
        mesh.materials.append(kit.materials['Rail'])
        if any(slots): mesh.materials.append(kit.materials['Ice'])
        mesh.polygons.foreach_set("material_index", np.array(slots,dtype=np.int32))
        mesh.update()

def finish():
    scene=bpy.context.scene
    for name,(pivot,b,slots) in kit.assemblies.items():
        mesh=bpy.data.meshes.new(name)
        for m in slots: mesh.materials.append(kit.materials[m])
        b.normal_update()
        for e in b.edges: e.smooth=e.calc_face_angle(0)<.85
        uv=b.loops.layers.uv.new('UVMap')
        for f in b.faces:
            axis=max(range(3),key=lambda i:abs(f.normal[i]))
            for l in f.loops:
                x,d,y=l.vert.co
                u,v=[(d,y),(-x,y),(-x,d)][axis]
                l[uv].uv=(u/1.8+.5,v/1.8+.5)
        b.to_mesh(mesh)
        b.free()
        mesh.update()
        obj=bpy.data.objects.new(name,mesh)
        scene.collection.objects.link(obj)
        obj.location=pivot
        bpy.context.view_layer.objects.active=obj
        mod=obj.modifiers.new('Polished edges','WEIGHTED_NORMAL')
        mod.keep_sharp=True
        assert bpy.ops.object.modifier_apply(modifier=mod.name)=={'FINISHED'}
    bpy.context.view_layer.update()
    if '--' in sys.argv:
        folder=Path(sys.argv[sys.argv.index('--')+1])
        folder.mkdir(parents=True,exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Dispatch.blend'))
    patina(scene)
    OUT.mkdir(exist_ok=True,parents=True)
    assert bpy.ops.export_scene.fbx(filepath=str(OUT/'Post.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
        mesh_smooth_type='FACE',colors_type='LINEAR',bake_anim=False,add_leaf_bones=False)=={'FINISHED'}
    print('Dispatch',len(scene.objects),'segments',sum(len(o.data.loop_triangles) for o in scene.objects),'tris')


if __name__=='__main__':
    build_frame()
    clock()
    interior()
    make_board(sys.modules[__name__])
    finish()
