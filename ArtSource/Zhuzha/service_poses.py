"""Reversible workshop poses. Only in the Blender source, never baked into FBX."""
from math import radians
import bpy
from mathutils import Vector
from zh_parts import point

MARKS = {
    1: 'Сборка', 17: 'Ручка', 48: 'Ящик · 270 мм',
    69: 'Замки', 96: 'Купол', 105: 'Вилка', 114: 'Вентилятор',
    120: 'Фиксаторы', 128: 'Фильтр', 155: 'Ящик закрыт', 157: 'Купол закрыт',
    165: 'Колпачок', 174: 'Винт', 184: 'Щётка · леска',
    206: 'Собрано', 218: 'Шкивы', 229: 'Крышки на месте',
    240: 'Винты валика', 250: 'Кассета валика', 271: 'Возврат'
}


def timeline(scene, objects):
    # Keys are relative to each part's installation point. Preserve the other
    # axes for posing by hand. Mirrored time intervals undo the actions in order.
    origins = {n:o.location.copy() for n,o in objects.items()}
    scene.frame_start = 1
    scene.frame_end = 271
    scene.render.fps = 24
    for t, label in MARKS.items():
        scene.timeline_markers.new(label,frame=t)

    # Presentation pivot in the source only. The animated inspection turn
    # brings the underside toward the default viewport. Hull still has its
    # physical origin between the wheels on the ground in the FBX.
    turn=bpy.data.objects.new('Inspection',None)
    objects['Hull'].users_collection[0].objects.link(turn)
    turn.location=(0,0,.235)
    turn.empty_display_size=.032
    objects['Hull'].parent=turn
    objects['Hull'].location=-turn.location
    for frame,factor in ((1,0),(155,0),(165,1),(257,1),(267,0)):
        turn.rotation_euler=(radians(50)*factor,radians(180)*factor,0)
        turn.keyframe_insert('rotation_euler',frame=frame)

    def track(name,keys,axis=None,back=None):
        o=objects[name]
        sequence=list(keys)
        if back:
            sequence.extend((back(t),val) for t,val in reversed(keys))
        for t,value in sequence:
            if axis is None:
                o.location=origins[name]+point(value)
                o.keyframe_insert('location',frame=t)
            else:
                o.rotation_euler[axis]=radians(value)
                o.keyframe_insert('rotation_euler',index=axis,frame=t)

    rest=(0,0,0)
    track('Handle',[(1,0),(17,42),(30,0)],0)
    track('Drawer',[(32,rest),(48,(0,0,270)),(49,(0,0,270)),(62,rest),
                    (229,rest),(239,(0,0,270)),(258,(0,0,270)),(267,rest)])
    track('DrawerLatch',[(30,rest),(32,(0,-4,0)),(62,(0,-4,0)),(64,rest),
                         (227,rest),(229,(0,-4,0)),(267,(0,-4,0)),(269,rest)])
    track('InletFlap',[(27,0),(32,90),(62,90),(67,0),
                       (145,0),(154,90),(267,90),(271,0)],0)
    for name,travel in [('OutletRear',73),('OutletFront',146)]:
        closed=(0,0,-travel)
        track(name,[(145,rest),(154,closed),(267,closed),(271,rest)])
    def close(t):
        return 157-round((t-63)*.42)
    for side,sign in (('L',1),('R',-1)):
        track('Latch'+side,[(63,0),(69,-sign*96)],1,close)
        track('Tab'+side,[(114,0),(120,-sign*90)],2,close)
        track('Cover'+side,[(208,rest),(212,(0,-41,0)),
                            (218,(105*sign,-68,0))],back=lambda t:437-t)
        track('Tensioner'+side,[(214,rest),(218,(sign*4.5,0,0)),(223,rest)])
        track('RollerBolt'+side,[(232,rest),(240,(0,-47,0))],back=lambda t:500-t)
        track('RollerBolt'+side,[(232,0),(240,540)],2,lambda t:500-t)
    track('Hood',[(69,0),(96,102)],0,close)
    track('Plug',[(96,rest),(100,(0,42,0)),(105,(150,106,10))],back=close)
    track('Fan',[(105,rest),(114,(0,128,0))],back=close)
    track('Filter',[(120,rest),(128,(0,138,0))],back=close)
    def replace(t):
        return 206-round((t-158)*.73)
    track('CapL',[(158,rest),(161,(0,-96,0)),(165,(-104,-183,-74))],back=replace)
    track('BoltL',[(165,rest),(170,(0,-44,0)),(174,(0,-212,0))],back=replace)
    track('BoltL',[(165,0),(170,-720)],2,replace)
    track('BrushL',[(174,rest),(179,(0,-106,0)),(184,(193,-106,0))],back=replace)
    track('RollerCaddy',[(240,rest),(249,(0,-158,0)),(251,(0,-158,0)),(258,rest)])
    scene.frame_set(1)
