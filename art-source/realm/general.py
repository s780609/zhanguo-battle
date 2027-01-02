"""大地圖的主將立像：騎馬和步行各一尊，用戰場上寫實的主將縮成 4,000 面。

    python3 art-source/realm/general.py [輸出資料夾]

原始模型在 art-source/warring-states：形狀從低面數版本再減，顏色從三十五萬面的版本一點一點取下來，
每級精細度各有自己的貼圖（近看 1024 見方、遠看 256），透明度那一格記「這裡染不染國色」（原本紅色的披風、袍、領巾、纓、甲緣）。
動作有待機、行走，存成每一格每根骨頭的矩陣，遊戲不用認識骨架。格式 WUZ7 見 docs/models.md。
"""
import json
import math
import os
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, '../warring-states')
SIZE = 1024
M = np.array(((-1., 0, 0), (0, 0, 1), (0, -1, 0)))          # Blender（右手、z 朝上、面朝 -y）→ 遊戲（左手、y 朝上、面朝 +z）
# 每個零件留多少面：(步行, 騎馬)。沒列的不要
MAN = {'Head_H': (420, 250), 'Helmet': (180, 110), 'JiangCrest': (200, 110), 'JiangTails': (0, 0), 'JiangScarf': (90, 50), 'Pauldron.L': (64, 36), 'Pauldron.R': (64, 36), 'JiangBeast.L': (70, 34), 'JiangBeast.R': (70, 34),
       'JiangCape': (0, 0), 'Torso_Chest': (230, 130), 'Torso_Abdomen': (150, 80), 'Tasset.L': (90, 56), 'Tasset.R': (90, 56), 'Flap_Back': (40, 24), 'Flap_Front': (50, 30), 'Hips_Belt': (70, 36), 'JiangBelt': (90, 40),
       'UpperArm.L': (60, 40), 'UpperArm.R': (60, 40), 'Forearm.L': (44, 28), 'Forearm.R': (44, 28), 'QinBracer.L': (50, 30), 'QinBracer.R': (50, 30), 'JiangCuff': (30, 16), 'Hand.L': (36, 24), 'Hand.R': (36, 24),
       'Fingers.L': (40, 24), 'Fingers.R': (40, 24), 'Thumb.L': (16, 10), 'Thumb.R': (16, 10), 'Thigh.L': (64, 40), 'Thigh.R': (64, 40), 'Shin.L': (60, 36), 'Shin.R': (60, 36), 'CavBoot.L': (90, 56), 'CavBoot.R': (90, 56),
       'Scabbard': (60, 36), 'JiangJade': (40, 24)}
HORSE = {'Horse': 740, 'Mane': 110, 'Tail': 100, 'Saddle': 100, 'SaddlePad': 80, 'Tack': 190, 'Reins': 60, 'WrapTail': 24}


def grab(path):
    """讀一個 gltf，回傳 (骨架, {零件名: 物件}, 這次多出來的動作)。"""
    before, acts = set(bpy.data.objects), set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, path))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next((o for o in new if o.type == 'ARMATURE'), None)
    return arm, {o.name.split('.0')[0]: o for o in new if o.type == 'MESH' and not o.name.startswith('Icosphere')}, {a.name.split('.')[0]: a for a in bpy.data.actions if a not in acts}


def rest(arm):
    if arm:
        arm.data.pose_position = 'REST'
        bpy.context.view_layer.update()


def grip(path, name):
    """握點在靜止姿勢的位置。兵器的座標是 glTF 裡握點那個節點的，匯入時骨頭的軸會改，所以直接從檔案算。"""
    nodes = json.load(open(os.path.join(SRC, path)))['nodes']
    up = {c: i for i, n in enumerate(nodes) for c in n.get('children', [])}
    i, m = next(i for i, n in enumerate(nodes) if n.get('name') == name), Matrix()
    while i is not None:
        n = nodes[i]
        x, y, z, w = n.get('rotation', (0, 0, 0, 1))
        m = Matrix.Translation(n.get('translation', (0, 0, 0))) @ Quaternion((w, x, y, z)).to_matrix().to_4x4() @ m
        i = up.get(i)
    c = Matrix.Rotation(math.pi / 2, 4, 'X')
    return c @ m @ c.inverted()


PIX = {}


def pixels(img):
    if img.name not in PIX:
        w, h = img.size
        a = np.empty(w * h * 4, np.float32)
        img.pixels.foreach_get(a)
        PIX[img.name] = a.reshape(h, w, 4)[..., :3]
    return PIX[img.name]


def image(mat, socket):
    """材質裡接到某個插孔的圖。"""
    bsdf = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    links = bsdf.inputs[socket].links
    node = links[0].from_node if links else None
    while node and node.type != 'TEX_IMAGE':
        node = next((l.from_node for i in node.inputs for l in i.links), None)
    return node.image if node else None


PLAIN = ('Head_H', 'CavBoot.L', 'CavBoot.R', 'QinBracer.L', 'QinBracer.R', 'Hand.L', 'Hand.R', 'Fingers.L', 'Fingers.R', 'Thumb.L', 'Thumb.R', 'Scabbard', 'JiangJade')      # 這些不染國色


class High:
    """高精度的一個零件：找最近的點，取它的顏色。"""

    def __init__(self, o):
        me, mw = o.data, np.array(o.matrix_world)
        me.calc_loop_triangles()
        n, k = len(me.vertices), len(me.loop_triangles)
        v, t, l, u = np.empty(n * 3), np.empty(k * 3, int), np.empty(k * 3, int), np.empty(len(me.loops) * 2)
        me.vertices.foreach_get('co', v)
        me.loop_triangles.foreach_get('vertices', t)
        me.loop_triangles.foreach_get('loops', l)
        me.uv_layers[0].data.foreach_get('uv', u)
        self.v = v.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
        self.t, self.uv = t.reshape(-1, 3), u.reshape(-1, 2)[l.reshape(-1, 3)]
        self.tree = BVHTree.FromPolygons(self.v.tolist(), self.t.tolist())
        mat = me.materials[0]
        self.color = pixels(image(mat, 'Base Color'))
        self.orm = image(mat, 'Roughness')
        self.orm = pixels(self.orm) if self.orm else None

    def take(self, p, n):
        hit = [self.tree.find_nearest(q) for q in p.tolist()]
        f, at = np.array([h[2] for h in hit]), np.array([tuple(h[0]) for h in hit])
        a, b, c = (self.v[self.t[f, i]] for i in range(3))
        e0, e1, e2 = b - a, c - a, at - a
        d00, d01, d11, d20, d21 = (np.einsum('ij,ij->i', x, y) for x, y in ((e0, e0), (e0, e1), (e1, e1), (e2, e0), (e2, e1)))
        k = np.maximum(d00 * d11 - d01 * d01, 1e-20)
        w1, w2 = np.clip((d11 * d20 - d01 * d21) / k, 0, 1), np.clip((d00 * d21 - d01 * d20) / k, 0, 1)
        uv = self.uv[f, 0] * (1 - w1 - w2)[:, None] + self.uv[f, 1] * w1[:, None] + self.uv[f, 2] * w2[:, None]
        def get(im):
            h, w = im.shape[:2]
            return im[np.clip((uv[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((uv[:, 0] % 1 * w).astype(int), 0, w - 1)]
        fold = np.cross(b - a, c - a)
        fold = np.einsum('ij,ij->i', fold / np.maximum(np.linalg.norm(fold, axis=1), 1e-12)[:, None], n)      # 跟低面數的面歪多少：布褶、甲片邊緣暗下去
        return get(self.color) * (.5 + .5 * np.clip(fold, 0, 1) ** 2)[:, None], (get(self.orm)[:, 0] if self.orm is not None else np.ones(len(p)))


def thin(o, want):
    """減面。回傳 (點, 三角形, 每個點的骨頭權重)。"""
    for m in list(o.modifiers):
        o.modifiers.remove(m)
    w = o.modifiers.new('w', 'WELD')
    w.merge_threshold = .0004
    deps = bpy.context.evaluated_depsgraph_get()
    n = len(o.evaluated_get(deps).data.polygons)
    if n > want:
        d = o.modifiers.new('d', 'DECIMATE')
        d.ratio = want / n
        d.use_collapse_triangulate = True
    bpy.context.view_layer.update()
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    e.calc_loop_triangles()
    mw, names = np.array(o.matrix_world), [g.name for g in o.vertex_groups]
    v = np.array([tuple(q.co) for q in e.vertices]) @ mw[:3, :3].T + mw[:3, 3]
    t = np.array([tuple(q.vertices) for q in e.loop_triangles])
    if o.parent_type == 'BONE':
        w = [{o.parent_bone: 1.0}] * len(v)
    else:
        w = []
        for q in e.vertices:
            g = sorted(((g.weight, names[g.group]) for g in q.groups if g.weight > .01), reverse=True)[:3]
            s = sum(x for x, _ in g) or 1
            w.append({b: x / s for x, b in g})
    return v, t, w


FAR = {'Horse': .3, 'Head_H': .2, 'Helmet': .5, 'Mane': .3, 'Tail': .3, 'Tack': .12}      # 遠看留幾成，沒列的兩成
SMALL = ('Thumb.L', 'Thumb.R', 'JiangJade', 'JiangCuff', 'JiangBeast.L', 'JiangBeast.R', 'Flap_Back', 'QinBracer.L', 'QinBracer.R', 'WrapTail', 'JiangCrest')     # 遠看不見，不做


def loft(rings, sides=4):
    """一圈一圈接起來的細長東西。rings 是 (中心, 兩個方向的半徑向量)。減面會把細桿和雉尾弄碎，所以這樣做。"""
    v, t = [], []
    for c, a, b in rings:
        v += [c + a * math.cos(math.tau * k / sides) + b * math.sin(math.tau * k / sides) for k in range(sides)]
    for i in range(len(rings) - 1):
        for k in range(sides):
            p, q = i * sides + k, i * sides + (k + 1) % sides
            t += [(p, q, q + sides), (p, q + sides, p + sides)]
    v = np.array(v)
    mid = v[:sides * 2].mean(0)
    f = v[list(t[0])]
    if np.cross(f[1] - f[0], f[2] - f[0]) @ (f.mean(0) - mid) < 0:
        t = [(a, c, b) for a, b, c in t]
    return v, t


def tails(high):
    """兩根雉尾：從冑頂沿著羽毛走到尾端，每隔一段量一次粗細。"""
    from scipy.sparse.csgraph import dijkstra
    from scipy.spatial import cKDTree
    out = []
    for side in (-1, 1):
        p = high.v[high.v[:, 0] * side > 0]
        p = p[np.random.default_rng(3).permutation(len(p))[:2500]]
        d = cKDTree(p).sparse_distance_matrix(cKDTree(p), .035).tocsr()
        far = dijkstra(d, indices=int(np.argmin(p[:, 2] + abs(p[:, 0]))))
        p, far = p[np.isfinite(far)], far[np.isfinite(far)]
        at = np.linspace(0, far.max(), 11)
        mid = np.array([p[abs(far - a) < far.max() / 20].mean(0) for a in at])
        rings = []
        for i, a in enumerate(at):
            go = mid[min(i + 1, 10)] - mid[max(i - 1, 0)]
            go /= np.linalg.norm(go)
            x = np.cross(go, (0, 1, 0))
            x /= np.linalg.norm(x)
            y = np.cross(go, x)
            q = p[abs(far - a) < far.max() / 20] - mid[i]
            thick = .25 if i == 10 else 1
            rings.append((mid[i], x * max(.014, 1.25 * np.std(q @ x)) * thick, y * max(.012, 1.25 * np.std(q @ y)) * thick))
        out.append(loft(rings, 3))
    n = len(out[0][0])
    return np.concatenate((out[0][0], out[1][0])), out[0][1] + [tuple(n + i for i in f) for f in out[1][1]]


# 纓矛從鐏到矛尖：高度（握點在 0）、左右、前後的半徑。中間是一束纓，上面是扁的矛葉
SPEAR = ((-1.166, .004, .004), (-1.14, .019, .019), (.44, .018, .018), (.45, .046, .046), (.50, .058, .058), (.60, .044, .044), (.67, .028, .028), (.72, .021, .021), (.82, .02, .028), (.88, .011, .04), (1.0, .008, .032), (1.12, .006, .022), (1.244, .001, .002))


def cape(high, low, wide, tall):
    """披風：從背後一格一格量外側的位置，重新編成一片布。減面會把下襬弄得參差不齊。"""
    from scipy.spatial import cKDTree
    v = high.v
    near = cKDTree(low[0])
    lo, hi = v[:, 2].min(), v[:, 2].max()
    rows = []
    for j in range(tall + 1):
        z = lo + .012 + (hi - lo - .03) * (j / tall) ** .9
        q = v[abs(v[:, 2] - z) < .035]
        q = q[q[:, 1] > -.03]                                  # 只要背後這一片，肩上往前包的那點被披膊蓋住
        x0, x1 = q[:, 0].min(), q[:, 0].max()
        row = []
        for i in range(wide + 1):
            x = x0 + (x1 - x0) * i / wide
            d = abs(q[:, 0] - x)
            c = q[d < max(.03, np.sort(d)[3] + 1e-6)]
            row.append(np.array((x, np.quantile(c[:, 1], .9), z)))
        rows.append(row)
    p = np.array(rows)
    p[:, :, 1] = (p[:, :, 1] * 2 + np.roll(p, 1, 1)[:, :, 1] * (np.arange(wide + 1) > 0) + np.roll(p, -1, 1)[:, :, 1] * (np.arange(wide + 1) < wide)) / (2. + (np.arange(wide + 1) > 0) + (np.arange(wide + 1) < wide))
    p = p.reshape(-1, 3)
    n, t = wide + 1, []
    for j in range(tall):
        for i in range(wide):
            a = j * n + i
            t += [(a, a + n, a + 1), (a + 1, a + n, a + n + 1)]
    f = np.cross(p[t[0][1]] - p[t[0][0]], p[t[0][2]] - p[t[0][0]])
    if f[1] < 0:
        t = [(a, c, b) for a, b, c in t]
    k = len(p)
    inner = p - np.array((0, .012, 0))                         # 裡面那一層，騎馬時從側面看得到
    w = [low[2][i] for i in near.query(p)[1]]
    return np.concatenate((p, inner)), t + [(k + a, k + c, k + b) for a, b, c in t], w + w


def face(o):
    """盔底下看不見的頭頂和後腦不要。"""
    import bmesh
    b = bmesh.new()
    b.from_mesh(o.data)
    b.transform(o.matrix_world)
    bmesh.ops.delete(b, geom=[f for f in b.faces if f.calc_center_median().z > 1.635 or f.calc_center_median().y > .02], context='FACES')
    b.transform(o.matrix_world.inverted())
    b.to_mesh(o.data)
    b.free()


def spear(at):
    v, t = loft([(np.array((0, 0, h)), np.array((a * 1.2, 0, 0)), np.array((0, b * 1.2, 0))) for h, a, b in SPEAR])
    m = np.array(at)
    return v @ m[:3, :3].T + m[:3, 3], t


class Low:
    def __init__(self):
        self.v, self.t, self.w, self.part, self.high = [], [], [], [], []

    def add(self, v, t, w, high, prefix=''):
        at, same, seen = len(self.v), {}, set()
        go = [same.setdefault(tuple(np.round(p, 4)), i) for i, p in enumerate(v)]
        keep = []
        for f in t:                                          # 減面後會剩下細到看不見的和重複的
            f = tuple(go[i] for i in f)
            if len(set(f)) == 3 and frozenset(f) not in seen and np.linalg.norm(np.cross(v[f[1]] - v[f[0]], v[f[2]] - v[f[0]])) > 1e-8:
                seen.add(frozenset(f))
                keep.append(f)
        t = keep
        self.v += list(v)
        self.t += [tuple(at + i for i in f) for f in t]
        self.w += [{prefix + b: x for b, x in q.items()} for q in w]
        self.part += [len(self.high)] * len(t)
        self.high.append(high)


def normals(v, t, part):
    """平滑法線，只在同一個零件裡平滑；轉得太急的邊留著。"""
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    u = f / np.maximum(np.linalg.norm(f, axis=1), 1e-12)[:, None]
    by = {}
    for i, tri in enumerate(t):
        for a in tri:
            by.setdefault((part[i], *np.round(v[a], 4)), []).append(i)
    out = np.zeros((len(t), 3, 3))
    for i, tri in enumerate(t):
        for k, a in enumerate(tri):
            near = [j for j in by[(part[i], *np.round(v[a], 4))] if u[j] @ u[i] > .35]
            n = f[near].sum(0)
            out[i, k] = n / max(np.linalg.norm(n), 1e-12)
    return out


def unwrap(v, t, part, room, size):
    """展開貼圖座標。room 是每個零件放大多少（臉要清楚一點）。回傳每個三角形三個角的座標。"""
    me = bpy.data.meshes.new('low')
    vv, tt = [], []
    go = {}
    for f, p in zip(t, part):                                # 每個零件乘上自己的倍率，展開後面積就照倍率分
        for a in f:
            if a not in go:
                go[a] = len(vv)
                vv.append(tuple(v[a] * room[p] + np.array((p * 20., 0, 0))))
        tt.append(tuple(go[a] for a in f))
    me.from_pydata(vv, [], tt)
    o = bpy.data.objects.new('low', me)
    bpy.context.collection.objects.link(o)
    for q in bpy.context.selected_objects:
        q.select_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=2.5 / size, area_weight=.2, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)
    assert len(me.polygons) == len(t), (len(me.polygons), len(t))
    out = uv[np.array([tuple(p.loop_indices) for p in me.polygons])]
    bpy.data.objects.remove(o)
    return out


def paint(low, v, t, uv, SIZE):
    """每個貼圖格取高精度模型上最近那一點的顏色。回傳 RGBA，第四格是染色。"""
    rgb, ao, done, who = np.zeros((SIZE, SIZE, 3)), np.ones((SIZE, SIZE)), np.zeros((SIZE, SIZE), bool), np.zeros((SIZE, SIZE), int)
    px, at, up = [[] for _ in low.high], [[] for _ in low.high], [[] for _ in low.high]
    for i, q in enumerate(uv * SIZE):
        lo, hi = np.floor(q.min(0) - 1).astype(int), np.ceil(q.max(0) + 1).astype(int)
        gx, gy = np.meshgrid(np.arange(max(0, lo[0]), min(SIZE, hi[0])), np.arange(max(0, lo[1]), min(SIZE, hi[1])))
        c = np.stack((gx.ravel() + .5, gy.ravel() + .5), 1)
        a, b, d = q
        k = (b[0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (b[1] - a[1])
        if abs(k) < 1e-9 or not len(c):
            continue
        w1 = ((c[:, 0] - a[0]) * (d[1] - a[1]) - (d[0] - a[0]) * (c[:, 1] - a[1])) / k
        w2 = ((b[0] - a[0]) * (c[:, 1] - a[1]) - (c[:, 0] - a[0]) * (b[1] - a[1])) / k
        pad = .7 / max(math.sqrt(abs(k)), .7)
        on = (w1 > -pad) & (w2 > -pad) & (w1 + w2 < 1 + pad)
        if on.any():
            w1, w2 = w1[on], w2[on]
            A, B, C = v[t[i]]
            px[low.part[i]].append(c[on].astype(int))
            out = np.cross(B - A, C - A)                      # 往外挪一點再找，才不會找到盔和甲的裡襯
            out = out / max(np.linalg.norm(out), 1e-12)
            at[low.part[i]].append(A + np.outer(w1, B - A) + np.outer(w2, C - A) + out * (.035 if SIZE < 512 else .012))
            up[low.part[i]].append(np.repeat(out[None], on.sum(), 0))
    for p, high in enumerate(low.high):
        if not px[p]:
            continue
        c, o = high.take(np.concatenate(at[p]), np.concatenate(up[p]))
        x, y = np.concatenate(px[p]).T
        rgb[y, x], ao[y, x], done[y, x], who[y, x] = c, o, True, high.red
    from scipy.ndimage import distance_transform_edt
    near = distance_transform_edt(~done, return_distances=False, return_indices=True)       # 空的地方往外抹開，縮小時才不會沾到黑邊
    rgb, ao, who = rgb[tuple(near)], ao[tuple(near)], who[tuple(near)]
    hi, lo = rgb.max(2), rgb.min(2)
    sat = (hi - lo) / np.maximum(hi, 1e-4)
    red = np.clip((sat - .38) / .1, 0, 1) * np.clip((rgb[..., 0] / np.maximum(rgb[..., 1], 1e-3) - 1.75) / .3, 0, 1) * who      # 只認紅的，金邊和皮膚不算
    grey = np.clip(hi / max(np.percentile(hi[red > .8], 96) if (red > .8).any() else 1, .1), 0, 1)[..., None]
    rgb = rgb * (1 - red[..., None]) + grey * red[..., None]
    rgb = (rgb * (.5 + .5 * ao[..., None])) ** .8              # 地圖上的人只有兩百多個像素高，深色的甲提亮一點才看得出甲片
    return (np.clip(np.concatenate((rgb, red[..., None]), 2), 0, 1) * 255 + .5).astype(np.uint8)


def turn(pose, bone, axis, deg):
    """骨頭再多轉一點，繞世界的軸。"""
    b = pose.bones[bone]
    m = b.matrix.copy()
    b.matrix = Matrix.Translation(m.translation) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-m.translation) @ m
    bpy.context.view_layer.update()


def act(arm, action, frame):
    arm.animation_data_create()
    arm.animation_data.action = action
    if arm.animation_data.action_slot is None and action.slots:
        arm.animation_data.action_slot = action.slots[0]
    bpy.context.scene.frame_set(int(frame), subframe=frame - int(frame))
    bpy.context.view_layer.update()


def breathe(man, t, ride):
    """待機：胸口起伏、慢慢轉頭、披風輕輕擺。t 是 0 到 1 一整圈。"""
    s, c = math.sin(math.tau * t), math.cos(math.tau * t)
    turn(man.pose, 'chest', 'X', .9 * math.sin(math.tau * 2 * t))
    turn(man.pose, 'head', 'Z', 9 * s)
    turn(man.pose, 'head', 'X', -1.5 * c - .9 * math.sin(math.tau * 2 * t))


def build(ride):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    PIX.clear()
    k, lods = int(ride), []
    hi_arm, hi, _ = grab('zhu_jiang.gltf')
    arm, lo, acts = grab('lod/zhu_jiang_lod2.gltf')
    rest(hi_arm), rest(arm)
    _, sp, _ = grab('weapons/mao_ying.gltf')
    sp = next(iter(sp.values()))
    sp.matrix_world = grip('zhu_jiang.gltf', 'prop.R') @ sp.matrix_world
    horse = None
    if ride:
        ha, hh, _ = grab('horse_riding.gltf')
        horse, hl, hacts = grab('lod/horse_riding_lod2.gltf')
        rest(ha), rest(horse)
    bpy.context.view_layer.update()
    face(lo['Head_H'])
    high = {}

    def look(o, red):
        if o.name not in high:
            high[o.name] = High(o)
            high[o.name].red = red
        return high[o.name]
    for far in (False, True):
        low = Low()
        for name, n in MAN.items():
            if far and name in SMALL:
                continue
            h = look(hi[name], name not in PLAIN)
            if name == 'JiangTails':
                v, t = tails(h)
                low.add(v, t, [{'head': 1.0}] * len(v), h, 'r.')
            elif name == 'JiangCape':
                low.add(*cape(h, thin(lo[name], 9999), *((4, 4) if far else (6, 8) if ride else (8, 9))), h, 'r.')
            else:
                low.add(*thin(lo[name], max(8, n[k] * (FAR.get(name, .2) if far else 1))), h, 'r.')
        v, t = spear(sp.matrix_world)
        low.add(v, t, [{'prop.R': 1.0}] * len(v), look(sp, True), 'r.')
        for name, n in (HORSE.items() if ride else ()):
            if not far or name not in SMALL:
                low.add(*thin(hl[name], max(8, n * (FAR.get(name, .2) if far else 1))), look(hh[name], name in ('SaddlePad', 'Saddle', 'WrapTail', 'Tack')), 'h.')
        v, t, size = np.array(low.v), np.array(low.t), 256 if far else SIZE
        uv = unwrap(v, t, low.part, [2.2 if h is look(hi['Head_H'], False) and not far else 1.0 for h in low.high], size)
        lods.append((low, v, t, normals(v, t, low.part), uv, paint(low, v, t, uv, size), size))
    arm.data.pose_position = 'POSE'
    if horse:
        horse.data.pose_position = 'POSE'

    def skin():
        """每根骨頭現在把靜止的點搬到哪裡。"""
        out = {}
        for pre, a in (('r.', arm), ('h.', horse)):
            if a:
                for b in a.pose.bones:
                    out[pre + b.name] = np.array(a.matrix_world @ b.matrix @ b.bone.matrix_local.inverted() @ A0[pre].inverted())
        return out
    A0 = {'r.': arm.matrix_world.copy(), 'h.': horse.matrix_world.copy() if horse else None}

    def seat():
        s = horse.pose.bones['saddle']
        arm.matrix_world = horse.matrix_world @ s.matrix @ s.bone.matrix_local.inverted() @ Matrix.Translation(s.bone.head_local)
        bpy.context.view_layer.update()
        r = horse.pose.bones['rein']
        m = r.matrix.copy()
        m.translation = horse.matrix_world.inverted() @ (arm.matrix_world @ arm.pose.bones['prop.L'].head)
        r.matrix = m
        bpy.context.view_layer.update()
    clips = []
    for name, frames, secs in (('idle', 24, 4.0), ('walk', 24, 32 / 24)):
        got = []
        for f in range(frames):
            p = f / frames
            if ride:
                arm.matrix_world = A0['r.']
                act(arm, acts['Ride'], 1)                      # 先設人：撥到第幾格是兩個一起撥的，騎姿只有一格，馬後設才對
                act(horse, hacts['Idle' if name == 'idle' else 'Walk'], 1 + 32 * p if name == 'walk' else 1)
                if name == 'idle':
                    s = math.sin(math.tau * p)
                    turn(horse.pose, 'neck1', 'X', 2.5 * s)
                    turn(horse.pose, 'head', 'X', 3 * math.sin(math.tau * p + 1))
                    turn(horse.pose, 'neck2', 'Z', 4 * math.sin(math.tau * p + 2))
                    turn(horse.pose, 'tail1', 'Y', 7 * math.sin(math.tau * 2 * p))
                breathe(arm, p, True)
                seat()
            else:
                act(arm, acts['Walk'] if name == 'walk' else acts['Stand_Ready'], 1 + 32 * p if name == 'walk' else 1)
                if name == 'idle':
                    breathe(arm, p, False)
            got.append(skin())
        clips.append((name, secs, got))
    return lods, clips


VERTEX = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', 'u1', 4), ('w', 'u1', 4)])


def main(out):
    for ride in (False, True):
        lods, clips = build(ride)
        name = 'realm-general-horse' if ride else 'realm-general-foot'
        save(os.path.join(out, name + '.bytes'), lods, clips, 2.0 if ride else 2.55)


def save(path, models, clips, scale):
    bones = sorted({b for m in models for q in m[0].w for b in q})
    at = {b: i for i, b in enumerate(bones)}
    lods = []
    for low, vv, tt, nn, uu, tex, size in models:
        ww = low.w
        seen, verts, index = {}, [], []
        for i, f in enumerate(tt):
            for k in (0, 2, 1):                              # 鏡射過，三角形要倒過來
                w = ww[f[k]]
                key = (*np.round(M @ vv[f[k]] * scale, 5), *np.round(M @ nn[i, k], 3), *np.round(uu[i, k], 5), tuple(sorted(w.items(), key=lambda e: -e[1])))
                if key not in seen:
                    seen[key] = len(verts)
                    verts.append(key)
                index.append(seen[key])
        d = np.zeros(len(verts), VERTEX)
        for j, q in enumerate(verts):
            d['p'][j], d['n'][j], d['uv'][j] = q[:3], q[3:6], q[6:8]
            w = [int(round(x * 255)) for _, x in q[8]]
            w[0] += 255 - sum(w)
            for s, (b, _) in enumerate(q[8]):
                d['b'][j, s], d['w'][j, s] = at[b], w[s]
        lods.append((d, np.array(index, '<u2'), tex, size))
    Q = np.eye(4)
    Q[:3, :3] = M * scale
    back = np.linalg.inv(Q)
    with open(path, 'wb') as f:
        f.write(b'WUZ7' + struct.pack('<3i', len(lods), len(bones), len(clips)))
        for d, ix, tex, size in lods:
            f.write(struct.pack('<3i', len(d), len(ix), size) + d.tobytes() + ix.tobytes() + tex.tobytes())
        for _, secs, got in clips:
            f.write(struct.pack('<if', len(got), secs))
            f.write(np.array([[(Q @ g[b] @ back)[:3] for b in bones] for g in got], '<f4').tobytes())
    print(os.path.basename(path), [len(ix) // 3 for _, ix, _, _ in lods], '個三角形', len(bones), '根骨頭', os.path.getsize(path) // 1024, 'KB')


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '../../Assets/Resources/Art'))
