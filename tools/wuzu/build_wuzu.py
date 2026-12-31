"""把 art-source/warring-states 的魏武卒 Blender 模型轉成戰場用的三種精細度。

用法：python build_wuzu.py <wei_wuzu.blend> <輸出.bytes>
需要 Python 3.13 和 bpy：pip install bpy==5.3.1 numpy

原模型是組件式的：身體約 18 萬個三角形，三張臉各 6 萬，武器分開。幾百人同場畫不動，所以：
1. 擺成 Stand_Ready 站姿，把程序化材質的底色烘到頂點上。
2. 三張臉（Head_A、B、C）各自減面，和共用的身體分開存；被兜鍪、衣領蓋住的部分先刪掉。
3. 甲片（約一千片小方塊）每片只留朝外的一面；遠距離拿掉甲片，改把顏色染到底下的甲殼上。
4. 其餘零件用 Decimate 減面。
5. 每個頂點標上零件編號和關節位置，由著色器轉動（和其他士兵同一套，見 Assets/Scripts/Art/Soldiers.cs 的 Part）。

輸出格式（小端序）：'WUZ3'、關節數 int32、每個關節（零件編號、xyz、膝蓋距離，5 個 float32）、精細度數量 int32，
之後每一級：臉數 int32，接著身體和每張臉各一塊：三角形數 int32，每個三角形 37 位元組：
零件（1）、三個頂點各為位置（int16×3，單位 0.1 公釐）、法線（int8×3，除以 127）、顏色 rgb（sRGB，各 1）。
座標和 Soldiers.cs 相同：x 向前、y 向上、z 向右手邊，公尺，逆時針為正面。
"""
import struct
import sys

import bpy  # 要先載入，bmesh 和 mathutils 才找得到
import bmesh
import numpy as np
from mathutils import Matrix, Vector, kdtree
from mathutils.bvhtree import BVHTree

SRC, OUT = sys.argv[-2], sys.argv[-1]
TO_GAME = Matrix(((0, -1, 0, 0), (0, 0, 1, 0), (-1, 0, 0, 0), (0, 0, 0, 1)))
BODY, LEG_L, LEG_R, ARM_THRUST, ARM_OFF, SHIN_L, SHIN_R, TASSET_L, TASSET_R, CROSSBOW = 0, 1, 2, 3, 10, 11, 12, 17, 18, 19
FACES = ['Head_A', 'Head_B', 'Head_C']
EYE = {'eye_white', 'iris', 'pupil'}
PLATES = {'lacq1', 'lacq2', 'lacq3'}
OMIT = {'Ge_Halberd': {'leather_dark'}, 'Crossbow': {'patina', 'leather_dark'}}      # 纏繩、腳踏環之類的細件，減面後只剩碎片
# 每一級：總目標、各零件的權重（沒列的是 1）、整個不要的材質
LODS = [
    dict(tris=15000, face=7000, faces=3, plates=True, drop={'cord', 'string'}, weight={'Plume': .5, 'Hips_Belt': .8, 'Fingers.L': 4, 'Fingers.R': 4, 'Hand.L': 2, 'Hand.R': 2, 'Thumb.L': 3, 'Thumb.R': 3, 'Helmet': 2.5, 'Ge_Halberd': 2.5, 'Crossbow': 1.5}),
    dict(tris=3300, face=1900, faces=3, plates=False, hull={'Plume'}, drop={'cord', 'string', 'fletch'}, weight={'Helmet': 2.5, 'Plume': .4, 'Fingers.L': .3, 'Fingers.R': .3, 'Thumb.L': .2, 'Thumb.R': .2, 'Hips_Belt': .5, 'Torso_Chest': 1.5, 'Ge_Halberd': 2.5}),
    dict(tris=1300, face=60, faces=1, plates=False, hull={'Plume', 'Quiver', 'Hips_Belt', 'Hand.L', 'Hand.R', 'RationBag', 'Scabbard'}, drop={'cord', 'string', 'fletch'},
         skip={'Fingers.L', 'Fingers.R', 'Thumb.L', 'Thumb.R', 'Quiver_Strap', 'Sword'}, weight={'Helmet': 4, 'Torso_Chest': 6, 'UpperArm.L': 1.6, 'UpperArm.R': 1.6, 'Hips_Belt': .4, 'Plume': .5, 'Ge_Halberd': 3, 'RationBag': .4, 'Scabbard': .4}),
]


def part_of(name):
    left, right = name.endswith('.L'), name.endswith('.R')
    base = name[:-2] if left or right else name
    if name == 'Ge_Halberd' or (left and base in ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Pauldron')):
        return ARM_THRUST
    if name == 'Crossbow':      # 平常提在右手；放箭時端平，近戰時揹到背上
        return CROSSBOW
    if right and base in ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Pauldron'):
        return ARM_OFF
    if base == 'Thigh':
        return LEG_L if left else LEG_R
    if base in ('Shin', 'Foot'):
        return SHIN_L if left else SHIN_R
    if base == 'Tasset':
        return TASSET_L if left else TASSET_R
    return BODY


def bake_colors(objs):
    """把每個材質的底色改接到發光，再烘到頂點色 Bake。金屬的漫射色是黑的，所以不能直接烘 DIFFUSE。"""
    sc = bpy.context.scene
    sc.render.engine, sc.cycles.device, sc.cycles.samples = 'CYCLES', 'CPU', 4
    for m in bpy.data.materials:
        if not m.node_tree:
            continue
        nt = m.node_tree
        bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None)
        if not bsdf or not out:
            continue
        em, src = nt.nodes.new('ShaderNodeEmission'), bsdf.inputs['Base Color']
        if src.is_linked:
            nt.links.new(src.links[0].from_socket, em.inputs[0])
        else:
            em.inputs[0].default_value = src.default_value
        nt.links.new(em.outputs[0], out.inputs[0])
    for o in objs:
        a = o.data.color_attributes.new('Bake', 'FLOAT_COLOR', 'POINT')
        o.data.color_attributes.active_color = a
        o.data.color_attributes.render_color_index = list(o.data.color_attributes).index(a)
        o.hide_render = o.hide_viewport = False      # Head_B、Head_C 在原檔裡是隱藏的
        o.hide_set(False)
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.bake(type='EMIT', target='VERTEX_COLORS')


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def islands(bm, faces):
    left, out = set(faces), []
    while left:
        stack, group = [left.pop()], []
        while stack:
            f = stack.pop()
            group.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g in left:
                        left.discard(g)
                        stack.append(g)
        out.append(group)
    return out


def simplify_armor(bm, mats, lod, col, center):
    """甲片：近看每片留一面，遠看整片刪掉、把顏色染到底下的甲殼（lacing）。"""
    faces = [f for f in bm.faces if mats[f.material_index] in PLATES]
    if not faces:
        return
    tree, tint = None, []
    shell = {v for f in bm.faces if mats[f.material_index] == 'lacing' for v in f.verts}
    groups, kill = islands(bm, faces), []
    tree = kdtree.KDTree(len(groups))
    for i, g in enumerate(groups):
        verts = {v for f in g for v in f.verts}
        mid = sum((v.co for v in verts), g[0].verts[0].co * 0) / len(verts)
        rgb = np.mean([v[col][:3] for v in verts], axis=0)
        tree.insert(mid, i)
        tint.append(rgb)
        out = mid - center
        out.z = 0
        front = max(g, key=lambda f: f.calc_area() * (1 if f.normal.dot(out) > 0 else .001))
        keep = {f for f in g if f.normal.dot(front.normal) > .985}
        for v in {v for f in keep for v in f.verts}:
            v[col] = (*rgb, 1)
        kill += [f for f in g if f not in keep] if lod['plates'] else g
    tree.balance()
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    if not lod['plates']:
        for v in shell:
            if v.is_valid:
                near = tree.find_n(v.co, 3)
                v[col] = (*np.mean([tint[i] for _, i, _ in near], axis=0), 1)


def decimate(bm, target):
    n = sum(len(f.verts) - 2 for f in bm.faces)
    if n <= target:
        return bm
    me = bpy.data.meshes.new('tmp')
    bm.to_mesh(me)
    o = bpy.data.objects.new('tmp', me)
    bpy.context.scene.collection.objects.link(o)
    mod = o.modifiers.new('d', 'DECIMATE')
    mod.ratio = target / n
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    out = bmesh.new()
    out.from_mesh(ev.to_mesh())
    ev.to_mesh_clear()
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(me)
    return out


def write(verts):
    a = np.array(verts, '<f4')
    t = np.zeros(len(a) // 3, [('p', 'u1'), ('v', [('x', '<i2', 3), ('n', 'i1', 3), ('c', 'u1', 3)], 3)])
    t['p'] = a[::3, 9]
    t['v']['x'], t['v']['n'], t['v']['c'] = np.round(a[:, :3] * 1e4).reshape(-1, 3, 3), np.round(a[:, 3:6] * 127).reshape(-1, 3, 3), np.round(a[:, 6:9] * 255).reshape(-1, 3, 3)
    return struct.pack('<i', len(t)) + t.tobytes()


def corners(bm, part, smooth, paint=False):
    """換成遊戲座標，攤成一個個三角形。smooth 用圓滑的法線。除了臉（paint），每面一色，和別的低多邊形士兵一致。"""
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    c, out = bm.verts.layers.float_color['Bake'], []
    bm.transform(TO_GAME)
    bm.normal_update()
    for f in bm.faces:
        flat = srgb(np.mean([v[c][:3] for v in f.verts], axis=0))
        for v in f.verts:
            out.append((*v.co, *(v.normal if smooth else f.normal), *(srgb(np.array(v[c][:3])) if paint else flat), part))
    return out


def cover(objs, dg):
    """兜鍪和衣領，用來判斷臉上哪裡看不到。"""
    trees = []
    for name in ('Helmet', 'Torso_Chest'):
        bm = bmesh.new()
        bm.from_mesh(bpy.data.objects[name].evaluated_get(dg).to_mesh())
        bm.transform(bpy.data.objects[name].matrix_world)
        trees.append(BVHTree.FromBMesh(bm))
    dirs = [Vector((x, y, z)).normalized() for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if x or y or z]
    return lambda p, n: all(any(t.ray_cast(p + d * .004, d, .4)[0] for t in trees) for d in dirs if d.dot(n) > .25)


def shrink_face(o, dg, lod, hidden):
    ev = o.evaluated_get(dg)
    bm = bmesh.new()
    bm.from_mesh(ev.to_mesh())
    ev.to_mesh_clear()
    bm.transform(o.matrix_world)
    bm.normal_update()
    mats = [m.name for m in o.data.materials]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if hidden(f.calc_center_median(), f.normal)], context='FACES')
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0002)
    n = sum(len(f.verts) - 2 for f in bm.faces)
    eyes = bm.copy()      # 眼睛分開減，不然小小的眼珠會先消失
    bmesh.ops.delete(eyes, geom=[f for f in eyes.faces if mats[f.material_index] not in EYE], context='FACES')
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if mats[f.material_index] in EYE], context='FACES')
    verts, room = [], lod['face']
    if lod['faces'] > 1:
        verts += corners(decimate(eyes, room // 8), BODY, True, True)
        room -= len(verts) // 3
    verts += corners(decimate(bm, room), BODY, True, True)
    print(f'  {o.name} 看得到的 {n} -> {len(verts) // 3}')
    return write(verts)


def main():
    bpy.ops.wm.open_mainfile(filepath=SRC)
    sc, rig = bpy.context.scene, bpy.data.objects['WeiWuzu_Rig']
    objs = [o for o in bpy.data.objects if o.type == 'MESH' and (o.parent == rig or o.find_armature() == rig)]
    print(len(objs), '個零件')
    bake_colors(objs)
    act = bpy.data.actions['Stand_Ready']
    rig.animation_data.action = act
    if rig.animation_data.action_slot is None and act.slots:
        rig.animation_data.action_slot = act.slots[0]
    sc.frame_set(1)
    dg = bpy.context.evaluated_depsgraph_get()

    def head(b):
        return tuple(TO_GAME @ (rig.matrix_world @ rig.pose.bones[b].head))
    hip = {s: head('thigh.' + s) for s in 'LR'}
    knee = {s: head('shin.' + s) for s in 'LR'}
    arm = {s: head('upper_arm.' + s) for s in 'LR'}
    joint = {BODY: (0, 0, 0, 0), ARM_THRUST: (*arm['L'], 0), ARM_OFF: (*arm['R'], 0), CROSSBOW: (*arm['R'], 0)}
    for s, a, b, c in (('L', LEG_L, SHIN_L, TASSET_L), ('R', LEG_R, SHIN_R, TASSET_R)):
        joint[a] = joint[c] = (*hip[s], 0)
        joint[b] = (*hip[s], hip[s][1] - knee[s][1])
    print('關節', joint)

    objs = [o for o in objs if o.name not in FACES]
    hidden = cover(objs, dg)
    data = b'WUZ3' + struct.pack('<i', len(joint)) + b''.join(struct.pack('<5f', k, *v) for k, v in joint.items()) + struct.pack('<i', len(LODS))
    for li, lod in enumerate(LODS):
        prepared = []
        for o in objs:
            if o.name in lod.get('skip', ()):
                continue
            ev = o.evaluated_get(dg)
            bm = bmesh.new()
            bm.from_mesh(ev.to_mesh())
            ev.to_mesh_clear()
            bm.transform(o.matrix_world)
            mats = [m.name for m in o.data.materials]
            col = bm.verts.layers.float_color['Bake']
            for v in bm.verts:      # 遊戲裡沒有金屬反光和漆面高光，照底色直接畫會太暗，和秦軍的黑甲分不開
                lacquer = any(mats[f.material_index] in PLATES | {'lacing'} for f in v.link_faces)
                gain = (3.2, 2.1, 2.1) if lacquer else (1.5, 1.5, 1.5)
                v[col] = (*(c * k for c, k in zip(v[col][:3], gain)), 1)
            bm.normal_update()
            center = sum((v.co for v in bm.verts), bm.verts[:][0].co * 0) / len(bm.verts)
            if not o.name.startswith('Pauldron'):
                center.x = center.y = 0
            simplify_armor(bm, mats, lod, col, center)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if mats[f.material_index] in lod['drop'] | OMIT.get(o.name, set())], context='FACES')
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
            bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=.0004)      # 靴子等零件的頂點是拆開的，不焊起來減不了面
            if o.name in lod.get('hull', ()):
                rgb = tuple(np.mean([v[col][:3] for v in bm.verts], axis=0)) + (1,)
                h = bmesh.ops.convex_hull(bm, input=bm.verts[:])
                bmesh.ops.delete(bm, geom=list({v for v in h['geom_interior'] + h['geom_unused'] if isinstance(v, bmesh.types.BMVert)}), context='VERTS')
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in set(g for g in h['geom'] if isinstance(g, bmesh.types.BMFace))], context='FACES')
                bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
                for v in bm.verts:
                    v[col] = rgb
            plates, solid = None, {'wood'} if o.name == 'Ge_Halberd' else PLATES if lod['plates'] else set()      # 甲片和戈的長桿已經最簡，再減會變形
            if any(m in solid for m in mats):
                plates = bm.copy()
                bmesh.ops.delete(plates, geom=[f for f in plates.faces if mats[f.material_index] not in solid], context='FACES')
                bmesh.ops.delete(bm, geom=[f for f in bm.faces if mats[f.material_index] in solid], context='FACES')
            area = sum(f.calc_area() for f in bm.faces)
            n = sum(len(f.verts) - 2 for f in bm.faces)
            prepared.append([o.name, bm, plates, n, area])
        fixed = sum(sum(len(f.verts) - 2 for f in p[2].faces) for p in prepared if p[2])
        room = lod['tris'] - fixed
        weight = [(p[4] ** .5) * lod['weight'].get(p[0], 1) if p[3] else 0 for p in prepared]
        verts, count = [], 0
        for (name, bm, plates, n, _), w in zip(prepared, weight):
            got = []
            if n:
                got.append(decimate(bm, max(8, int(room * w / sum(weight)))))
            if plates:
                got.append(plates)
            part, k = part_of(name), 0
            for b in got:
                tri = corners(b, part, name == 'Helmet' and li < 2)
                k += len(tri) // 3
                verts += tri
            count += k
            print(f'  {li} {name:14s} {n:6d} -> {k}')
        a = np.array(verts, '<f4')
        print(f'第 {li} 級：身體 {count} 個三角形，範圍 {a[:, :3].min(0)} – {a[:, :3].max(0)}')
        data += struct.pack('<i', lod['faces']) + write(verts) + b''.join(shrink_face(bpy.data.objects[f], dg, lod, hidden) for f in FACES[:lod['faces']])
    open(OUT, 'wb').write(data)
    print(OUT, len(data))


main()
