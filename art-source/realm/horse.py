"""馬場的馬：把戰場寫實馬的粗版再縮小，連低頭吃草的姿勢一起存成 horse.json。馬改過才要重跑：python3 horse.py"""
import json
import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, '../warring-states/lod/horse_lod3.gltf')


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=SRC)
    return next(o for o in bpy.data.objects if o.type == 'ARMATURE')


def shrink(faces):
    """全部併成一個，縮到 faces 面。回傳 (點, 三角形, 是不是鬃尾)。"""
    deps, verts, tris, dark = bpy.context.evaluated_depsgraph_get(), [], [], []
    share = {'Horse': .80, 'Mane': .08, 'Tail': .12}
    for o in [o for o in bpy.data.objects if o.type == 'MESH' and o.name.split('.')[0] in share]:
        me = bpy.data.meshes.new_from_object(o.evaluated_get(deps))
        me.transform(o.matrix_world)
        q = bpy.data.objects.new('q', me)
        bpy.context.collection.objects.link(q)
        w = q.modifiers.new('w', 'WELD')
        w.merge_threshold = .004
        bpy.context.view_layer.update()
        n = len(q.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
        d = q.modifiers.new('d', 'DECIMATE')
        d.ratio = min(1, faces * share[o.name.split('.')[0]] / n)
        bpy.context.view_layer.update()
        e = q.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
        e.calc_loop_triangles()
        at = len(verts)
        verts += [tuple(v.co) for v in e.vertices]
        tris += [tuple(at + i for i in t.vertices) for t in e.loop_triangles]
        dark += [o.name[:5] != 'Horse'] * len(e.loop_triangles)
        bpy.data.objects.remove(q)
    return verts, tris, dark


if __name__ == '__main__':
    arm = load()
    print(sorted(b.name for b in arm.data.bones))
    print([(o.name, len(o.data.polygons)) for o in bpy.data.objects if o.type == 'MESH'])
    out = {}
    for name, bend in (('stand', 0), ('graze', 1)):
        arm = load()
        if arm.animation_data:
            arm.animation_data.action = None
        for b in arm.pose.bones:
            b.matrix_basis = Matrix()
        if bend:                                        # 脖子往下、頭往前
            for b, deg in (('neck1', 62), ('neck2', 40), ('head', -12)):
                if b in arm.pose.bones:
                    p = arm.pose.bones[b]
                    bpy.context.view_layer.update()
                    m = arm.matrix_world @ p.matrix
                    turn = Matrix.Translation(m.translation) @ Matrix.Rotation(math.radians(deg), 4, 'X') @ Matrix.Translation(-m.translation)
                    p.matrix = arm.matrix_world.inverted() @ turn @ m
        bpy.context.view_layer.update()
        for far, n in ((0, 210), (1, 34)):
            v, t, d = shrink(n)
            lo, hi = [min(p[i] for p in v) for i in range(3)], [max(p[i] for p in v) for i in range(3)]
            print(name, len(t), lo, hi)
            out[f'{name}{far}'] = {'v': [[round(c, 4) for c in (p[0], p[2], -p[1])] for p in v], 't': t, 'dark': d}      # Blender 的 z 朝上換成 y 朝上；x 鏡射與否不影響
    json.dump(out, open(os.path.join(HERE, 'horse.json'), 'w'), separators=(',', ':'))
