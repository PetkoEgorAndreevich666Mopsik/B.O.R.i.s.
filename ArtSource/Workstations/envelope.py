"""C-07 series 47. Metres in Unity axes. Build with workstations.py -- --envelope."""
coats.update(plaster="a59b8b",stone="918575",deep="5f594f",edge="94816e",urethane="403c39")
# The drum is centred on the work surface, not the offset mullion in the panorama.
CX = .7
BACK, FRONT = -6.60, 2.31
LENGTH, MID = FRONT-BACK, (FRONT+BACK)*.5

# Both gangs of close-spaced prestressed ribs share a single metric source.
# Realise geometry before FBX export. Keep the two origins at the room datum.
def rib_gang(side):
    box('stone',(CX+side*.535,3.854,MID),(.194,.278,LENGTH),.011,seg=3)
    label = 'LeftRibs' if side < 0 else 'RightRibs'
    finish(label)
    ob = assemblies[label][0]
    group=bpy.data.node_groups.new('C07 span '+label,'GeometryNodeTree')
    group.interface.new_socket(name='Geometry', in_out='INPUT', socket_type='NodeSocketGeometry')
    group.interface.new_socket(name='Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')
    def node(kind,x,y):
        item=group.nodes.new(kind)
        item.location=x,y
        return item
    source=node('NodeGroupInput',-500,-110)
    points=node('GeometryNodeMeshLine',-500,120)
    points.inputs['Count'].default_value=5
    points.inputs['Offset'].default_value=convert((side*.416,0,0))
    inst=node('GeometryNodeInstanceOnPoints',-200,100)
    unique=node('GeometryNodeRealizeInstances',60,100)
    end=node('NodeGroupOutput',275,100)
    for a,o,b,i in ((points,'Mesh',inst,'Points'),(source,'Geometry',inst,'Instance'),
                    (inst,'Instances',unique,'Geometry'),(unique,'Geometry',end,'Geometry')):
        group.links.new(a.outputs[o],b.inputs[i])
    mod=ob.modifiers.new('Ribs on pitch 416 mm','NODES')
    mod.node_group=group
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    old=len(ob.data.polygons)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    assert len(ob.data.polygons)==5*old and ob.data.uv_layers.active
    ob.select_set(False)

rib_gang(-1)
rib_gang(1)
box('stone',(CX,3.846,MID),(.546,.292,LENGTH),.014,seg=3)
box('deep',(CX,3.994,MID),(4.96,.016,LENGTH),.003)
# End bearing flares smoothly into the side soffits. The near end returns
# hide the curtain track behind the nose without obstructing the heading.
box('stone',(CX,3.846,-6.465),(12.0,.303,.268),.017,seg=3)
for side in (-1,1):
    def span(m,x1,x2,low,high,z1,z2,r=.006):
        box(m,(CX+side*(x1+x2)/2,(low+high)/2,(z1+z2)/2),
            (x2-x1,high-low,z2-z1),r,seg=2)
    span('stone',2.426,2.637,3.62,3.996,-6.33,FRONT,.016)
    span('plaster',2.622,6.0,3.836,3.985,-6.33,FRONT,.009)
    # True seven-sided reveals. The luminaire diffusers and the vent blades
    # have room to sit inside the soffit instead of crossing concrete.
    def field(lo,hi,za=-6.33,zb=FRONT):
        span('plaster',lo,hi,3.70,3.837,za,zb,.0045)
    field(2.637,3.09)
    field(3.39,4.585)
    field(4.895,6.0)
    field(3.09,3.39,-6.33,-4.42)
    field(3.09,3.39,.82,FRONT)
    for start,stop in ((-6.33,-5.56),(-3.92,-2.62),(-.98,.32),(1.96,FRONT)):
        field(4.585,4.895,start,stop)
    for z in (-4.74,-1.8,1.14):
        span('deep',4.586,4.894,3.726,3.84,z-.819,z+.819)
    # Extruded metal perimeter with a rolled brass lip, deep black plenum
    # and four angled blades held by shouldered straps at 1.27 m centres.
    span('black',3.09,3.39,3.777,3.84,-4.42,.82)
    for x in (3.085,3.395):
        span('iron',x-.016,x+.016,3.688,3.713,-4.446,.846,.003)
        span('edge',x-.003,x+.003,3.686,3.69,-4.439,.839,.001)
    for j in range(4):
        x=CX+side*(3.145+.063*j)
        box('cast',(x,3.725,-1.8),(.013,.065,5.202),.003,rot(side*21,'Z'),2)
    for z in (-4.42,-3.11,-1.8,-.49,.82):
        span('iron',3.085,3.395,3.689,3.707,z-.014,z+.014,.003)
        for off in (3.084,3.396):
            p=V((CX+side*off,3.689,z))
            rod('edge',p,p-Y*.005,.007,10)
    span('plaster',2.426,6.0,3.54,3.707,2.072,FRONT,.014)
finish('Crown')

# Skirts sit tight to the two long walls. The floor has just two sealed
# longitudinal expansion joints. Their shoulders are not a drainage channel.
for s in (-1,1):
    box('cast',(CX+s*5.99,.054,-1.83),(.022,.108,9.48),.005,seg=2)
    box('iron',(CX+s*5.982,.103,-1.83),(.015,.009,9.48),.003)
    seam=CX+s*2.105
    box('black',(seam,.0005,-1.862),(.026,.003,9.425),.0008)
    for j in (-1,1):
        box('edge',(seam+j*.016,.0013,-1.862),(.006,.0034,9.425),.001,seg=2)
# Two flush vulcanised pads, asymmetric so the right hand passage stays free.
for x0,x1,z0,z1 in ((-5.278,-3.21,-5.09,2.30),(4.8,6.678,-5.64,-2.68)):
    box('urethane',((x0+x1)/2,.003,(z0+z1)/2),(x1-x0,.008,z1-z0),.003,seg=3)
    for x in (x0+.011,x1-.011):
        box('cast',(x,.006,(z0+z1)/2),(.019,.005,z1-z0-.026),.002,seg=2)
    for z in (z0+.011,z1-.011):
        box('cast',((x1+x0)/2,.006,z),(x1-x0-.006,.005,.019),.002,seg=2)
finish('Treads')
