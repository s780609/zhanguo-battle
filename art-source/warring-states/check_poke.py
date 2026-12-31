"""檢查每張臉的皮膚有沒有頂穿冑、帽。用法: python check_poke.py xxx.blend 冑帽物件...   (臉上的點: 往內射得到冑、往外射不到 = 露在外面)"""
import sys, bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=sys.argv[1])
def tree(o):
    me = o.data; mw = o.matrix_world
    return BVHTree.FromPolygons([mw @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
for KIND, g in ((k, g) for g in sys.argv[2:] for k in ('skin', 'beard')):
    t = tree(bpy.data.objects[g]); r = []
    for h in 'ABCDEFGH':
        o = bpy.data.objects['Head_' + h]; me = o.data; mw = o.matrix_world
        skin = {i for i, m in enumerate(me.materials) if m.name.startswith(KIND)}
        vs = {v for p in me.polygons if p.material_index in skin for v in p.vertices}
        n, worst, at = 0, 0, None
        for i in list(vs)[::3]:
            p = mw @ me.vertices[i].co
            d = Vector((p.x, p.y - 0.004, 0)).normalized()
            if abs(p.x) < 0.045 or p.z < 1.50 or p.z > 1.70:
                continue
            a = t.ray_cast(p - d * 1e-5, -d, 0.012); b = t.ray_cast(p + d * 1e-5, d, 0.08)
            if a[0] and not b[0]:
                n += 1
                if a[3] > worst: worst, at = a[3], p.copy()
        r.append(f"{h}:{n}" + (f"({worst*1000:.1f}mm @{at.x:.3f},{at.y:.3f},{at.z:.3f})" if n else ''))
    print('POKE', g, {'skin': '皮膚', 'beard': '鬍鬚'}[KIND], ' '.join(r))
