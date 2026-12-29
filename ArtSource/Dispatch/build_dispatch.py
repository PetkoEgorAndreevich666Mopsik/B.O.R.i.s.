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
        if front:
            girder((0,1617,0),45,1180,54)
        if hatch:
            girder((0,1512,0),w-46,36,54)
            girder((0,1865,0),w-89,663,9,'Ice',1)
            for sign in (-1,1):
                girder((sign*345,1267,0),98,457,8,'Ice',1)
                girder((sign*295,1265,0),23,460,46)
                disk((sign*204,1488,3),14,78,'Nickel',axis='x',n=14)
        else:
            girder((x,1617,-3),w-84,1166,8,'Ice',1)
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
    girder((-4255,1469,1519),86,2941,2605,'Wall',6)
    extrude((0,2968,0),[(-4290,225),(-1144,225),(-1144,2177),(-1784,2818),(-4290,2818)],80,'Slate',4,axis='y')
    for x,d in ((-4207,2780),(-1800,2780),(-1180,2160),(-1180,250),(-1180,1615),(-1180,535)):
        girder((x,1465,d),64,2930,64)
        for y in (30,2255,2880):
            girder((x,y,d),74,43,74,'Iron',2)
    section('Luminaire',(-2900,2926,1440))
    box((0,-21,0),895,232,47,'Rail',77,5,axis='y')
    box((0,-57,0),822,176,84,'Light',72,33,axis='y')
    frame((0,-46,0),866,204,24,84,14,'Nickel',3,axis='y')
    for i in range(-3,4):
        pipe([(i*99,-50,-92),(i*99,-92,-77),(i*99,-106,-44),(i*99,-106,44),(i*99,-92,77),(i*99,-50,92)],4,'Iron')
    bar((-406,-105,0),(406,-105,0),4,'Iron')
    wall('Facade',(-3000,0,2780),2400,0,front=True)
    wall('Splay',(-1490,0,2470),620*sqrt(2),-pi/4,hatch=True)
    wall('Side',(-1180,0,1230),1930,-pi/2,side=True)
    section('Structure',(0,0,0))
    # Door opens away from the counter. The hinge pin is on the corridor side.
    section('Door',(-1137,0,535),-pi/2)
    for x in (-1028,-46): girder((x,1108,-37),84,2180,54)
    girder((-537,69,-37),937,103,54)
    girder((-537,2155,-37),938,98,54)
    girder((-537,885,-37),938,80,54)
    girder((-537,500,-37),913,739,24,'Slate',4)
    girder((-537,1514,-37),915,1190,10,'Ice',1)
    for side in (-1,1):
        for y in (137,830,940,2088): girder((-537,y,-37+side*14),908,24,22,'Iron',1)
        for x in (-973,-101): girder((x,1514,-37+side*14),27,1140,22,'Iron',1)
        box((-1025,1090,-37+side*32),50,191,16,'Iron',15,3)
    for y in (187,1080,2020):
        disk((0,y,0),15,118,'Iron',axis='y',bevel=2)
        girder((-23,y,-12),51,61,16,'Nickel',1)
        for sign in (-1,1):
            disk((0,y+sign*42,0),18,26,'Nickel','y',bevel=1.5)
    section('Lever',(-1137,0,535),-pi/2)
    for side in (-1,1):
        disk((-1025,1110,-37+side*62),19,51,'Nickel',bevel=3)
        box((-954,1110,-37+side*88),171,33,32,'Nickel',14,5)
    section('Hatch',(-1490,1488,2470),-pi/4)
    frame((0,-224,0),558,443,23,9,24,'Iron',2)
    girder((0,-224,0),516,399,6,'Ice',1)
    for side in (-1,1): turn((0,-401,0), [(side*z,r) for z,r in ((2,18),(17,20),(20,13),(34,14),(36,21),(49,23),(54,17),(57,10))],'Nickel',n=18)
    section('Tray',(-1490,0,2470),-pi/4)
    girder((0,1017,0),586,12,77,'Seal')
    # Three-piece steel spill tray sits below the swing path.
    girder((0,982,4),632,21,301,'Iron')
    for sign in (-1,1):
        girder((sign*306,999,4),15,22,299,'Nickel')
        for k in (-1,1): girder((sign*195,995,4+k*145),209,12,9,'Nickel',1)

def clock():
    x,y,z=-3000,2576,2810
    section('Time',(x,y,z))
    disk((0,0,55),8,31,'Iron',n=12)
    turn((0,0,0),[(0,231),(20,243),(77,240),(86,230),(86,218),(52,215),(39,215),(39,192),(0,192)],'Rail',n=64,loop=True)
    turn((0,0,0),[(72,240),(77,243),(79,243),(85,236),(83,234)],'Nickel',n=64,loop=True)
    disk((0,0,41),217,13,'Cream',n=64)
    for i in range(60):
        a=i*pi/30
        box((192*sin(a),192*cos(a),49),8 if i%5==0 else 3.7,26 if i%5==0 else 12,2,'Ink',angle=-a)
    # Narrow stencil digits screened under the hands.
    glyphs=('abcefg','cf','acdeg','acdfg','bcdf','abdfg','abdefg','acf','abcdefg','abcdfg')
    for i in range(1,13):
        a=i*pi/6
        for j,digit in enumerate(str(i)):
            px=152*sin(a)+24*(j-(len(str(i))-1)*.5)
            py=152*cos(a)
            for code,dx,dy in zip('abcdefg',(0,-8,8,0,-8,8,0),(16,8,8,0,-8,-8,-16)):
                if code in glyphs[int(digit)]:
                    w,h=(15,4) if dx==0 else (4,11)
                    box((px+dx,py+dy,48.3),w,h,1.3,'Ink')
    for name,d,s,w in [('Hours',55,130,16),('Minutes',61,180,11)]:
        section(name,(x,y,z+d))
        extrude((0,0,0),[(-w*.5,-30),(w*.5,-30),(w*.48,s*.8),(0,s),(-w*.48,s*.8)],4,'Ink',.8)
    section('Time',(x,y,z))
    disk((0,0,67),17,13,'Ink',bevel=2)
    disk((0,0,76),9,9,'Nickel',bevel=1)
    turn((0,0,0),[(82,218),(85,218),(93,130),(96,30)],'Ice',n=64)

def interior():
    section('Furniture',(0,0,0))
    extrude((0,791,0),[(-4208,2068),(-2170,2068),(-1745,1680),(-1214,1680),(-1214,2126),(-1815,2743),(-4208,2743)],54,'Oak',9,axis='y',segments=3)
    girder((-2996,897,2700),2366,165,41,'Oak')
    girder((-2996,987,2640),2381,29,192,'Oak')
    girder((-1263,897,1920),29,166,469,'Oak')
    girder((-1316,987,1920),206,29,478,'Oak')
    for x in [-1885,-4177]: girder((x,382,2334),47,764,507,'Rail')
    girder((-1240,382,1895),47,764,425,'Rail')
    girder((-3916,405,2409),525,716,605,'Rail')
    girder((-3916,41,2420),491,68,510,'Seal')
    for y,h in ((612,128),(460,152),(219,312),(717,72)):
        girder((-3916,y,2098),493,h-5,26,'Slate')
        if h<90: continue
        frame((-3916,y+12,2083),132,46,8,7,6,'Iron',1)
        bar((-3974,y+25,2056),(-3858,y+25,2056),7,'Nickel')
        for x in (-3974,-3858): disk((x,y+25,2070),9,30,'Iron',n=12)
    # Fluted oxhide with rolled seam, small caster wheels.
    section('Chair',(-3135,0,1670),radians(16))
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
    section('Lamp',(-3810,818,2307))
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
    pipe([(0,20,0),(-121,10,84),(-177,7,221),(-163,7,363),(-158,-63,358)],4,'Seal',6)

def switchboard():
    x,y,z=-2280,1510,231
    section('Box',(x,y,z))
    box((0,0,8),800,710,16,'Rail',19,4)
    frame((0,0,105),793,700,188,17,26,'Slate',4)
    frame((0,0,192),814,716,25,20,37,'Rail',3)
    frame((0,0,205),752,656,8,9,11,'Seal',1)
    for u in (-382,382):
        for h in (-334,334): screw(u,h,205,1.19)
    for u in (-1270,-640):
        disk((u,281,5),13,17,'Rail',n=12,bevel=1)
        disk((u,281,15),5,17,'Nickel',n=10)
    for h in (-287,282):
        # Common bars, ceramic separators and fasteners on the backplate.
        girder((2,h,30),478,38,27,'Ink')
        girder((3,h,45),468,28,12,'Iron')
        for k in range(12):
            u=-198+36*k
            girder((u,h,57),31,32,17,'Nickel',1)
            disk((u,h,69),7,10,'Iron',n=8)
            box((u,h,74),11,1.7,1.4,'Ink',angle=.56)
    for h in (-205,205):
        disk((381,h,224),16,103,'Iron','y',bevel=2)
        disk((381,h,224),18,38,'Nickel','y',bevel=1)
    # Incoming conduit and collar, rising left to the ceiling.
    pipe([(-371,29,86),(-447,29,86),(-486,33,86),(-520,49,86),(-543,75,86),(-551,107,86),(-551,1421,86)],34,'Iron',24)
    disk((-407,29,86),46,26,'Nickel','x',18,2)
    for h in (198,731,1251):
        girder((-551,h,29),146,56,40)
        disk((-551,h,86),41,39,'Iron','y',18,2)
        for u in (-603,-499): bolt(u,h,51,.7)
    for i in range(3):
        h=(1-i)*174
        girder((0,h,59),660,39,27,'Iron',2)
        for u in (-312,310):
            girder((u,h,34),28,33,41,'Rail')
            disk((u,h,73),9,11,'Nickel',n=6)
        for v in (-1,1): girder((0,h+v*19,74),672,9,12,'Nickel',1)
        for k in range(10):
            u=-240 if not k else -169+(k-1)*48
            w=92 if not k else 46
            box((u,h,121),w,104,86,'Porcelain',4,1.6,segments=1)
            box((u,h,166),w-2,91,29,'Cream',4,2,segments=1)
            for sign in (-1,1):
                disk((u,h+sign*32,181),6,3,'Iron',n=10)
                box((u,h+sign*32,183),9,1.8,1,'Seal',angle=.45)
            if k:
                box((u,h,183),23,29,14,'Ink',3,1)
                box((u,h+7,192),25,14,14,'Rail',3,1)
                disk((u,h-52,121),7,5,'Seal','y',10)
                disk((u,h-56,121),4.7,7,'Iron','y',10)
        girder((266,h,115),64,95,38,'Iron')
        for k in range(8): girder((244+7*k,h,142),5,86,70,'Porcelain',1)
        section('Breaker'+str(i),(x-240,y+h,z+181))
        box((0,0,2),69,33,11,'Ink',7,2)
        for u in (-17,17): box((u,0,9),29,29,28,'Signal',4,3)
        box((0,0,26),67,12,16,'Signal',4,2)
        section('Box',(x,y,z))
    section('Apron',(x,y,z))
    for h,n in [(-267,80),(-87,63),(87,63),(267,80)]:
        girder((0,h,180),570,n,12,'Porcelain',2)
    for u in (-315,315):
        girder((u,0,180),62,614,13,'Porcelain',2)
        for h in (-281,281): screw(u,h,187,1.05)
    # Each small breaker has one continuous conductor to a unique conduit slot.
    section('Harness',(x,y,z))
    for i in range(3):
        for k in range(9):
            u,h=-169+48*k,(1-i)*174
            j=9*i+k
            slack=8+5*((j*7)%9)
            a=-300-5*k
            b=62+6*k
            # Hand-tucked service loops with independent end points at the gland.
            reach=h-74-7*sin(j*5.3)
            path=[(u,h-52,121),(u,h-64,121),(u-3,h-67-slack*.32,122),(u-25,reach-slack*.68,109+k*3),
                  (u-60,reach-slack*.73,b+30),(u*.44-169,reach+5*sin(j*1.7),b+10),
                  (a+42,h-87+slack*.52,b),(a+9,h-84,b),(a,h-76,b),
                  (a-8,h*.34-8,b),(-365,31+(1-i)*10,b),(-428,31+(1-i)*10,b)]
            pipe(path,2.55,['Blue','Signal','Buff','Ink'][(j*3)%4],8)
    section('Shutter',(x+381,y,z+224))
    # Clear vertical aperture aligned with the three handles.
    girder((-295,0,0),569,648,19,'Rail',3)
    girder((-704,0,0),86,648,19,'Rail',3)
    for k in (-1,1): girder((-620,267*k,0),82,114,19,'Rail',2)
    frame((-380,0,0),748,660,29,15,18,'Iron',3)
    frame((-620,0,13),122,459,17,13,18,'Nickel',2)
    girder((-620,0,8),89,429,6,'Ice',1)
    for k in (-1,1):
        box((-292,k*249,15),474,22,21,'Iron',10,5)
        for h in (-218,218): screw(-620+k*51,h,21,.62)
    disk((-703,0,18),33,20,'Nickel',bevel=3)
    for k in (-1,1): bolt(-703+k*24,0,28,.64)
    for k in (-1,1): box((-292,k*249,-15),474,22,21,'Iron',10,5)
    section('Latch',(x+381-703,y,z+224+30))
    box((0,27,0),28,88,23,'Iron',13,5)
    disk((0,0,15),14,10,'Nickel',n=6,bevel=1)
    disk((0,0,-27),10,58,'Iron',n=16)
    box((-23,0,-56),72,15,6,'Nickel',5,1)
    section('Shutter',(x+381,y,z+224))
    extrude((-239,79,11),[(-64,-46),(64,-46),(0,65)],4,'Ochre',1.5)
    extrude((-239,79,14),[(-53,-41),(53,-41),(0,53)],3,'Ink',1)
    extrude((-239,79,16),[(3,29),(-13,-8),(2,-7),(-4,-34),(17,3),(-2,0),(14,29)],2,'Ochre')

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
    OUT.mkdir(exist_ok=True,parents=True)
    assert bpy.ops.export_scene.fbx(filepath=str(OUT/'Post.fbx'),object_types={'MESH'},axis_forward='-Z',axis_up='Y',
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,
        mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False)=={'FINISHED'}
    print('Dispatch',len(scene.objects),'segments',sum(len(o.data.loop_triangles) for o in scene.objects),'tris')
    if '--' in sys.argv:
        folder=Path(sys.argv[sys.argv.index('--')+1])
        folder.mkdir(parents=True,exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=str(folder/'Dispatch.blend'))

if __name__=='__main__':
    build_frame()
    clock()
    interior()
    switchboard()
    finish()
