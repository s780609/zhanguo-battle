"""第二步：把烘好色的原始模型組成各兵種，減成三級精細度，寫成遊戲的 .bytes。

用法：python build_units.py [--faces] <bake.py 的輸出資料夾> <輸出資料夾> 兵種...（all 是全部）
--faces 只換臉：讀回輸出資料夾裡已經有的 .bytes，身體照抄，一個位元組都不動。
需要 Python 3.13 和 bpy：pip install bpy==5.3.1 numpy

- 原始模型在這個 repo 的 art-source/warring-states：同一副骨架，身體、甲、武器都是分開的零件。
- 姿勢照原作 soldier_core.py 的算法擺（骨頭的旋轉以 T-pose 的世界軸表示），動作由著色器再轉。
- 衣、甲、飾邊、馬毛不存顏色，只存染色代號和深淺，七國的顏色由遊戲載入時染（ModelFile.cs）。
- 頭上的國別飾物也由遊戲加，這裡只記下頭頂的位置。
格式 WUZ5 見 docs/models.md。
"""
import math
import os
import struct
import sys

import bpy  # 要先載入，bmesh 和 mathutils 才找得到
import bmesh
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

BODY, LEG_L, LEG_R, THRUST, LEG_A, LEG_B, WHEEL, CHOP, SWEEP, SHOOT, OFF, SHIN_L, SHIN_R, NECK, SHIELD, SHIN_A, SHIN_B, TASSET_L, TASSET_R = range(19)
NU_STOCK, NU_STRING, NU_BOLT, NU_UPPER, NU_FORE = range(25, 30)      # 弩兵：弩身、弦、弩矢、上臂、前臂和手，裝填時各自動；其他時候一起當作 SHOOT
RIDER_BODY, THIGH_L, THIGH_R, CALF_L, CALF_R = range(20, 25)      # 騎手和馬分開，倒下時才摔得下來（19 是武卒的弩）
NONE, CLOTH, DARK, PLATE, TRIM, COAT = range(6)
DYE = {**dict.fromkeys(['robe', 'robe_col', 'robe_hem', 'robe_alt', 'robe_sk', 'lan_robe', 'han_robe', 'yan_coat', 'jg_red', 'jg_dred', 'lacq_red', 'pad', 'x_cloth'], CLOTH), **dict.fromkeys(['trous', 'khaki', 'lacq_blk', 'han_trous', 'yan_trous', 'jg_black', 'x_dark'], DARK),
       **dict.fromkeys(['lacing', 'helm_d', 'cap', 'cham_l', 'x_plate'] + [a + b for a in ('bz', 'hide', 'hb', 'han') for b in '123'], PLATE),
       **dict.fromkeys(['bz_rim', 'hide_rim', 'hb_rim', 'bz_lace', 'hb_lace', 'headband', 'han_trim', 'han_lace', 'jg_trim', 'x_trim'], TRIM), 'skin_horse': COAT}
PLATES = {a + b for a in ('bz', 'hide', 'hb', 'chu', 'han', 'jg') for b in '123'} | {'chu_cloud'}
CORDS = {'bz_lace', 'hb_lace', 'chu_lace', 'han_lace', 'jg_lace', 'string', 'cord', 'wcord', 'fletch'}
EYES = {'eye_white', 'iris', 'pupil', 'h_eye'}
SKIN = {'skin'} | {'skin_' + t for t in 'ABCDEFGH'}


# ---------------------------------------------------------------- 讀原始檔

class Piece:
    """一個零件：頂點（T-pose 世界座標）、三角形、材質、顏色、骨頭權重。"""

    def __init__(self, name, v, t, m, mats, c, w):
        self.name, self.v, self.t, self.m, self.mats, self.c, self.w = name, v, t, m, mats, c, w
        self.part, self.joint, self.weight = BODY, None, 1.0


def load(folder, blend, names):
    """有 <blend>_add.blend（後來才加的兵器、換過的臉，見 bake.py）就先從那裡拿，其餘的零件照舊從 <blend>.blend 拿"""
    path, got = os.path.join(folder, blend), {}
    for f in [path + '_add.blend'] * os.path.exists(path + '_add.blend') + [path + '.blend']:
        bpy.ops.wm.open_mainfile(filepath=f)
        rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
        rig.data.pose_position = 'REST'
        bpy.context.view_layer.update()
        bones = {b.name: (rig.matrix_world @ b.head_local, b.parent.name if b.parent else None) for b in rig.data.bones}
        for name in names:
            if name in got or name not in bpy.data.objects:
                continue
            o = bpy.data.objects[name]
            me = o.data
            me.calc_loop_triangles()
            n, k = len(me.vertices), len(me.loop_triangles)
            v, t, m, c = np.empty(n * 3), np.empty(k * 3, int), np.empty(k, int), np.empty(n * 4)
            me.vertices.foreach_get('co', v)
            me.loop_triangles.foreach_get('vertices', t)
            me.loop_triangles.foreach_get('material_index', m)
            me.color_attributes['Bake'].data.foreach_get('color', c)
            mw = np.array(o.matrix_world)
            v = v.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
            w = {}
            if o.parent_type == 'BONE':
                w[o.parent_bone] = np.ones(n)
            else:
                groups = [g.name for g in o.vertex_groups]
                for i, q in enumerate(me.vertices):
                    for g in q.groups:
                        if g.weight > .001:
                            w.setdefault(groups[g.group], np.zeros(n))[i] = g.weight
            got[name] = Piece(name, v, t.reshape(-1, 3), m, [x.name for x in me.materials], c.reshape(-1, 4)[:, :3], w)
    return bones, [got[n] for n in names]


# ---------------------------------------------------------------- 姿勢（算法同原作 soldier_core.py）

I3 = Matrix.Identity(3)
def Rx(a): return Matrix.Rotation(math.radians(a), 3, 'X')
def Ry(a): return Matrix.Rotation(math.radians(a), 3, 'Y')
def Rz(a): return Matrix.Rotation(math.radians(a), 3, 'Z')


class Pose(dict):
    def __init__(self, bones):
        self.bones = bones

    def fk(self):
        out = {}
        def get(n):
            if n not in out:
                h, par = self.bones[n]
                m = Matrix.Translation(h) @ self.get(n, I3).to_4x4() @ Matrix.Translation(-h)
                if n + '_loc' in self:
                    m = Matrix.Translation(self[n + '_loc']) @ m
                out[n] = get(par) @ m if par else m
            return out[n]
        for n in self.bones:
            get(n)
        return out

    def above(self, n):
        return self.fk()[self.bones[n][1]].to_3x3()

    def point(self, n, rest, world):
        self[n] = Vector(rest).normalized().rotation_difference(self.above(n).inverted() @ Vector(world).normalized()).to_matrix()

    def orient(self, n, ra, wa, rb, wb):
        def f(a, b):
            a, b = Vector(a).normalized(), Vector(b)
            b = (b - b.project(a)).normalized()
            return Matrix((a, b, a.cross(b))).transposed()
        self[n] = self.above(n).inverted() @ f(wa, wb) @ f(ra, rb).transposed()

    def world(self, n, q):
        r = self.above(n)
        self[n] = r.inverted() @ q @ r @ self.get(n, I3)

    def arm(self, s, upper, fore, grip):
        x = '.L' if s > 0 else '.R'
        self.point('upper_arm' + x, (s, 0, 0), upper)
        self.orient('forearm' + x, (s, 0, 0), fore, (0, -1, 0), grip)
        self.point('hand' + x, (0, -1, 0), grip)
        return self

    def roll(self, n, rest, target):
        m = self.fk()[n].to_3x3()
        z = (m @ Vector((0, -1, 0))).normalized()
        a, t = m @ Vector(rest), Vector(target)
        a, t = (a - z * a.dot(z)).normalized(), (t - z * t.dot(z)).normalized()
        self.world(n, Matrix.Rotation(math.atan2(z.dot(a.cross(t)), a.dot(t)), 3, z))
        return self


def stand(b, spread=6.0, toe=10.0):
    p = Pose(b)
    p['hips_loc'] = Vector((0, 0, -.84 * (1 - math.cos(math.radians(spread)))))
    p['thigh.L'], p['thigh.R'] = Ry(-spread), Ry(spread)
    p['foot.L'], p['foot.R'] = Ry(spread) @ Rz(toe), Ry(-spread) @ Rz(-toe)
    return p


def hang(p, s):
    return p.arm(s, (s * .17, .02, -1), (s * .11, -.12, -1), (0, -1, -.12))


def pole(p):
    """長兵：戒備時著色器會把整隻手往後轉 66 度把戟放平，所以立著的時候手肘要先往前抬。"""
    return p.arm(-1, (-.28, -.62, -.80), (-.22, -.72, .66), (0, 0, 1)).roll('prop.R', (0, 0, 1), (-1, 0, 0))


def blade(p):
    return p.arm(-1, (-.24, -.02, -1), (-.2, -.95, -.12), (.02, -.42, .9)).roll('prop.R', (1, 0, 0), (0, -1, 0))


def two_edge(p):      # 銳士：長劍舉在身前偏右
    return p.arm(-1, (-.2, -.2, -1), (.1, -.95, .1), (-.05, -.38, .92)).roll('prop.R', (1, 0, 0), (0, -1, 0))


def shield(p):
    return p.arm(1, (.26, -.10, -1), (.16, -.62, -.70), (-1, .04, .10)).roll('prop.L', (1, 0, 0), (.10, -1, 0))


def aim_nu(p):
    """端弩：右手握在扳機後面，左手從下面托著弩身。"""
    p.arm(-1, (-.30, -.42, -.82), (.46, -.80, .36), (.02, -1, .03)).roll('prop.R', (1, 0, 0), (0, 0, 1))
    r = p.fk()['prop.R'] @ p.bones['prop.R'][0]
    grab(p, 1, (r.x, r.y - .15, r.z + .005), (.05, -.45, -.85, -.45, -.75, .45), (1, -.3, 0))
    return p


def aim_bow(p):
    return p.arm(1, (.30, -1, .02), (.05, -1, .04), (0, 0, 1)).arm(-1, (-.55, -.55, -.60), (.70, -.72, .42), (0, 0, 1))


def rein(p, s=1):
    return p.arm(s, (s * .16, -.12, -1), (-s * .22, -.90, -.05), (-s * .3, -.25, 1))


def drive(p):
    for s in (1, -1):
        p.arm(s, (s * .20, -.20, -1), (-s * .16, -1, .16), (0, -.25, 1))
    return p


def grab(p, s, at, elbow, grip=(0, 0, 1)):
    """手握在 at 的直桿上（舉旗用）：從 elbow 猜的上臂、前臂方向開始，一步步試到握點對上。"""
    x = '.L' if s > 0 else '.R'
    rng = np.random.default_rng(1)
    def off(q):
        p.arm(s, q[:3], q[3:], grip)
        return (p.fk()['prop' + x] @ p.bones['prop' + x][0] - Vector(at)).length
    best, step = np.array(elbow, float), .3
    d = off(best)
    while d > .004 and step > .001:
        tries = best + rng.normal(0, step, (24, 6))
        ds = [off(q) for q in tries]
        if min(ds) < d:
            best, d = tries[int(np.argmin(ds))], min(ds)
        else:
            step *= .6
    off(best)
    print('握點差', round(d, 3), '公尺', flush=True)
    return p


def sit(b):
    p = Pose(b)
    p['hips_loc'] = Vector((0, .02, -.785))
    for s, x in ((1, '.L'), (-1, '.R')):
        p['thigh' + x] = Ry(-s * 40) @ Rx(-50) @ Rz(s * 30)
        p['shin' + x] = Rx(64)
        p['foot' + x] = Rx(-14) @ Rz(s * 8)
        p['tasset' + x] = Ry(-s * 6) @ Rx(24)
    p['flap_front'], p['flap_back'], p['spine'] = Rx(-58), Rx(50), Rx(3)
    return p


def apply(pieces, fk, move=None):
    for p in pieces:
        v, total = np.zeros_like(p.v), np.zeros(len(p.v))
        for b, w in p.w.items():
            m = np.array(fk[b])
            v += (p.v @ m[:3, :3].T + m[:3, 3]) * w[:, None]
            total += w
        p.v = v / np.maximum(total, 1e-6)[:, None]
        if move is not None:
            m = np.array(move)
            p.v = p.v @ m[:3, :3].T + m[:3, 3]


# ---------------------------------------------------------------- 另外做的零件

def solid(name, v, t, mat, color, bone, part=BODY):
    v = np.array(v, float)
    p = Piece(name, v, np.array(t, int), np.zeros(len(t), int), [mat], np.tile(np.array(color, float), (len(v), 1)), {bone: np.ones(len(v))})
    p.part = part
    return p


def lathe(name, ring, axis, center, mat, color, bone, seg=20):
    """繞軸轉出來的東西：ring 是 (沿軸的位置, 半徑)。"""
    a = Vector(axis).normalized()
    u = a.orthogonal().normalized()
    w = a.cross(u)
    v = [Vector(center) + a * x + (u * math.cos(k * math.tau / seg) + w * math.sin(k * math.tau / seg)) * r for x, r in ring for k in range(seg)]
    t = []
    for i in range(len(ring) - 1):
        for k in range(seg):
            p, q = i * seg + k, i * seg + (k + 1) % seg
            t += [(p, q, p + seg), (q, q + seg, p + seg)]
    return solid(name, [tuple(q) for q in v], t, mat, color, bone)


# ---------------------------------------------------------------- 組兵種

TRUNK = ['Torso_Chest', 'Torso_Abdomen', 'Hips_Belt']
ARMS = [n + s for n in ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb') for s in ('.L', '.R')]
LEGS = [n + s for n in ('Thigh', 'Shin') for s in ('.L', '.R')]
FEET = ['Foot.L', 'Foot.R', 'Wrap.L', 'Wrap.R']
SKIRT = ['Tasset.L', 'Tasset.R', 'Flap_Front', 'Flap_Back']
QIN = ['QinTasset.L', 'QinTasset.R', 'QinFlap_Front', 'QinFlap_Back', 'QinCollar', 'QinBrow', 'QinBracer.L', 'QinBracer.R']
SHOULDER = ['Pauldron.L', 'Pauldron.R']
BRACER = ['QinBracer.L', 'QinBracer.R']
BOOTS = ['CavBoot.L', 'CavBoot.R']
JINNU = ['JinnuCap', 'JinnuGuard', 'JinnuSash', 'JinnuQuiver', 'JinnuShoe.L', 'JinnuShoe.R']
YAN = ['YanCap', 'YanFur', 'YanBelt', 'YanSkirt.L', 'YanSkirt.R', 'YanFlap_Front', 'YanFlap_Back', 'YanCuff.L', 'YanCuff.R', 'YanBootFur.L', 'YanBootFur.R']
JIANG = ['JiangCrest', 'JiangTails', 'JiangScarf', 'JiangCape', 'JiangBeast.L', 'JiangBeast.R', 'JiangBelt', 'JiangJade', 'JiangCuff']
HEI = ['RuishiHair', 'RuishiCollar', 'RuishiBelt', 'RuishiWrap.L', 'RuishiWrap.R', 'JinnuShoe.L', 'JinnuShoe.R']
HEADS = ['Head_A', 'Head_B', 'Head_C']
# 原始檔有八張臉（Head_A 到 Head_H），每個兵種挑三張，不同兵種才不會都長一樣。零件表裡一律寫 HEADS，載入時照這張表換掉。
# A 年輕鵝蛋臉、B 清瘦八字髭、C 國字臉鬍渣、D 圓臉絡腮鬍、E 花白鬍老兵、F 少年、G 寬顴黑臉細髭、H 長髯（主將）
FACES = {'ji': 'GAD', 'dao': 'CAG', 'dun': 'DBA', 'xijia': 'CED', 'jiji': 'BFD', 'nu': 'AEG', 'nublade': 'AEG', 'jinnu': 'EFC', 'jinnublade': 'EFC', 'ruishi': 'BGC', 'qi': 'GDA', 'beidi': 'DGE', 'qishe': 'GFE',
         'lead': 'HBE', 'guard': 'BCG', 'che': 'EBF', 'bearer': 'ACG', 'bearerqi': 'CBD'}
LOOK = ['ABC']      # 正在轉的兵種用的三張
BUZU = TRUNK + ARMS + LEGS + HEADS
ZHAO = ['ZhaoTorso', 'ZhaoCap', 'ZhaoSkirt.L', 'ZhaoSkirt.R', 'ZhaoFlap_Front', 'ZhaoFlap_Back', 'Hips_Belt', 'QinBracer.L', 'QinBracer.R', 'CavBoot.L', 'CavBoot.R',
        'Quiver', 'Scabbard', 'Sword', 'Bow'] + ARMS + LEGS + HEADS
LAN = ['JijiLan' + n for n in ('Hair', 'Crown', 'Tails', 'Sash', 'Skirt.L', 'Skirt.R', 'Flap_Front', 'Flap_Back')]
CHU = ['QinGreave.L', 'QinGreave.R', 'ChuCrest', 'ChuAntlers', 'ChuPlume', 'ChuCollar', 'ChuSpaulder.L', 'ChuSpaulder.R', 'ChuSash']
RIDER = TRUNK + ARMS + LEGS + SKIRT + HEADS + ['CavBoot.L', 'CavBoot.R']


def human_part(name, right, left, seated):
    base, side = (name[:-2], name[-1]) if name[-2:] in ('.L', '.R') else (name, '')
    if base == 'JiangCuff':
        return left
    if base in ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Pauldron', 'QinBracer', 'JiangBeast', 'YanCuff'):
        if base in ('Pauldron', 'JiangBeast') and side == 'L' and left in (SHIELD, BODY):
            return BODY
        if base == 'UpperArm' and side == 'L' and left == SHIELD:
            return BODY      # 盾只會平移，上臂和披膊留在肩上，肩膀才不會冒出一截袖子
        return left if side == 'L' else right
    if base in ('Long_Sword', 'Ruishi_Sword', 'Ruishi_Sword_Far', 'Sword_Hand', 'Long_Ji', 'Ge_Long', 'Spear', 'Ji_Halberd', 'Crossbow', 'Jin_Nu', 'Mao_Ying'):
        return right
    if base in ('Shield', 'Bow', 'Round'):
        return left
    if seated:
        return BODY
    if base == 'Thigh':
        return LEG_L if side == 'L' else LEG_R
    if base in ('Shin', 'Foot', 'Wrap', 'QinGreave', 'CavBoot', 'JinnuShoe', 'RuishiWrap', 'YanBootFur'):
        return SHIN_L if side == 'L' else SHIN_R
    if base in ('Tasset', 'QinTasset', 'JijiLanSkirt', 'YanSkirt'):
        return TASSET_L if side == 'L' else TASSET_R
    return BODY


def load_nu(bones, got):
    """把弦從弩身拆出來、拉到弩機上，原模型的弩矢放進矢道：檔案裡是裝好箭的樣子，著色器再放開或拉上。這時還是 T-pose：-y 向前、x 是上下、z 是左右。"""
    nu, bolt = next(p for p in got if p.name in ('Crossbow', 'Jin_Nu')), next(p for p in got if p.name == 'Bolt')
    on = np.array(nu.mats)[nu.m] == 'string'
    string = Piece('Nu_String', nu.v.copy(), nu.t[on], nu.m[on], nu.mats, nu.c, nu.w)
    nu.t, nu.m = nu.t[~on], nu.m[~on]
    used = np.unique(string.t)
    middle = used[np.abs(string.v[used, 2] - (string.v[used, 2].min() + string.v[used, 2].max()) / 2) < .05]      # 弦有三圈點，中間那圈往後拉
    string.v[middle, 1] += PULL
    nock, lo, hi = string.v[middle].mean(0), bolt.v[np.unique(bolt.t)].min(0), bolt.v[np.unique(bolt.t)].max(0)
    got.remove(bolt)
    bolt = Piece('Nu_Bolt', bolt.v + nock + (.006, 0, 0) - ((lo[0] + hi[0]) / 2, hi[1], (lo[2] + hi[2]) / 2), bolt.t, bolt.m, bolt.mats, bolt.c, nu.w)
    bolt.w = {'prop.R': np.ones(len(bolt.v))}
    string.part = bolt.part = SHOOT
    got.append(string)
    return bolt


def nu_parts(got):
    """弩兵的兩隻手和弩分開記，裝填時才能各自動。關節一樣是兩肩中間；膝蓋距離的欄位記弩頭在前方多遠（手臂記左手負、右手正）。"""
    nose = max(-p.v[:, 1].min() for p in got if p.name in ('Crossbow', 'Jin_Nu'))
    for p in got:
        if p.part == SHOOT:
            b = base_name(p.name)
            p.part = {'Nu_String': NU_STRING, 'Nu_Bolt': NU_BOLT, 'Crossbow': NU_STOCK, 'Jin_Nu': NU_STOCK, 'UpperArm': NU_UPPER, 'Pauldron': NU_UPPER}.get(b, NU_FORE)
            p.joint = (*p.joint[:3], -nose if p.name.endswith('.L') else nose)
    return got


PULL = .2      # 弦拉到弩機的距離
GRIP = .82, 1.364      # 握點（T-pose）的 |x| 和 z


def longer(p, by, start=.35):
    """長兵加長：握點往前 start 公尺以外的部分整段推出去，矛頭不變形。"""
    f = -p.v[:, 1]
    top = f.max()
    head = top - .75      # 矛頭和橫枝
    p.v[:, 1] -= np.clip((f - start) / max(head - start, .01), 0, 1) * by


def shorter(p, k, start=.12):
    f = -p.v[:, 1]
    p.v[:, 1] = np.where(f > start, -(start + (f - start) * k), p.v[:, 1])


def bigger(p, k):
    c = np.array((-GRIP[0], 0, GRIP[1]))
    p.v = c + (p.v - c) * k


ON_HORSE = {BODY: RIDER_BODY, LEG_L: THIGH_L, TASSET_L: THIGH_L, SHIN_L: CALF_L, LEG_R: THIGH_R, TASSET_R: THIGH_R, SHIN_R: CALF_R}


def person(folder, blend, names, pose, right=BODY, left=OFF, seated=False, move=None, edit=None, extra=(), mounted=False):
    look = dict(zip(HEADS, ('Head_' + t for t in LOOK[0])))
    bones, got = load(folder, blend, [look.get(n, n) for n in names])
    got.sort(key=lambda p: list(look.values()).index(p.name) if p.name in look.values() else -1)      # 臉照表上的順序
    if 'ZhaoCap' in names:
        split_cap(got)
    thin(got)
    for p in got:
        if edit and p.name in edit:
            edit[p.name](p)
    for p in extra:
        got.append(p(bones, got) if callable(p) else p)
    for p in got:
        if p.part == BODY:
            p.part = human_part(getattr(p, 'home', p.name), right, left, seated and not mounted)
            if mounted:
                p.part = ON_HORSE.get(p.part, p.part)
    fk = pose(bones).fk()
    if not seated:      # 長兵的鐏要拄在地上
        for p in got:
            if p.name in ('Ji_Halberd', 'Long_Ji', 'Spear', 'Ge_Long'):
                p.v[:, 1] += (fk['prop.R'] @ bones['prop.R'][0]).z - p.v[:, 1].max()
    apply(got, fk, move)
    mv = move or Matrix.Identity(4)
    def at(b): return game(mv @ fk[b] @ bones[b][0])
    hip, knee = {s: at('thigh.' + s) for s in 'LR'}, {s: at('shin.' + s) for s in 'LR'}
    arm = {s: at('upper_arm.' + s) for s in 'LR'}
    mid = tuple((arm['L'][i] + arm['R'][i]) / 2 for i in range(3))
    both = right == left == SHOOT
    joint = {LEG_L: (*hip['L'], 0), TASSET_L: (*hip['L'], 0), SHIN_L: (*hip['L'], hip['L'][1] - knee['L'][1]),
             LEG_R: (*hip['R'], 0), TASSET_R: (*hip['R'], 0), SHIN_R: (*hip['R'], hip['R'][1] - knee['R'][1]), BODY: (0, 0, 0, 0), SHIELD: (0, 0, 0, 0),
             RIDER_BODY: (*((hip['L'][i] + hip['R'][i]) / 2 for i in range(3)), 0), THIGH_L: (*hip['L'], 0), THIGH_R: (*hip['R'], 0), CALF_L: (*knee['L'], 0), CALF_R: (*knee['R'], 0)}
    if mounted:
        print('髖', *(np.round(hip[s], 3) for s in 'LR'), '膝', *(np.round(knee[s], 3) for s in 'LR'), '踝', *(np.round(at('foot.' + s), 3) for s in 'LR'), flush=True)
    for p in got:
        if p.part == SHIELD and base_name(p.name) not in ('Shield', 'Round'):      # 左前臂：平常和盾一起動，倒下時留在身上
            p.joint = (*at('forearm.L'), 1)
            continue
        held = not seated and base_name(getattr(p, 'home', p.name)) in WEAPONS      # 步兵手上的兵器記 1，著色器才分得出是手還是劍（垂下、收進鞘）
        p.joint = (*mid, 0) if both and p.part == SHOOT else joint.get(p.part) or (*arm['L' if p.part == left and p.part != right else 'R'], int(held))
    lid = next((p for p in got if p.name in ('Helmet', 'Hair')), None)
    crown = None
    if lid is not None:
        top = mv @ fk['head'] @ Vector((0, .004, float(REST_TOP[lid.name])))
        crown = (*game(top), 1.0 if lid.name == 'Helmet' else 0.0)
    return got, crown, {b: mv @ fk[b] @ bones[b][0] for b in ('prop.L', 'prop.R')}


WEAPONS = {'Long_Sword', 'Ruishi_Sword', 'Ruishi_Sword_Far', 'Sword_Hand', 'Ji_Halberd'}
REST_TOP = {'Helmet': 1.785, 'Hair': 1.80}


def game(p):
    return (-p[1], p[2], -p[0])


HORSE_PARTS = {}
for _s, _front, _hind in (('L', LEG_A, LEG_B), ('R', LEG_B, LEG_A)):      # A：左前右後，B：右前左後
    HORSE_PARTS['front' + _s] = (_front, _front + 11, ['f_upper.' + _s, 'f_fore.' + _s], ['f_cannon.' + _s, 'f_pastern.' + _s], 'f_fore.' + _s, 'f_cannon.' + _s)
    HORSE_PARTS['hind' + _s] = (_hind, _hind + 11, ['h_thigh.' + _s, 'h_gaskin.' + _s], ['h_cannon.' + _s, 'h_pastern.' + _s], 'h_gaskin.' + _s, 'h_cannon.' + _s)


def few(q, tol):
    """折線 q 留哪幾點，才不會離原來的線超過 tol。"""
    if len(q) < 3:
        return list(range(len(q)))
    d = q[-1] - q[0]
    k = np.clip((q - q[0]) @ d / max(d @ d, 1e-12), 0, 1)
    off = np.linalg.norm(q - q[0] - k[:, None] * d, axis=1)
    i = int(off.argmax())
    return few(q[:i + 1], tol)[:-1] + [i + j for j in few(q[i:], tol)] if off[i] > tol else [0, len(q) - 1]


def straps(p, name, tol, lift, near):
    """挽具的皮帶只有兩到五公分寬，減面後會剩一片片黑色的三角形，壓在布上像破洞。重建成乾淨的帶子：每條只留朝外那面，
    照彎曲的程度挑幾圈點，抬高 lift，才不會被減過面的馬身和布蓋住；銅扣、銅環換成平的小銅片。near 是 False 就只留身上的寬帶子。
    只移動原來的頂點，骨頭權重照舊。"""
    v, label, t, m = p.v.copy(), islands(p.t, len(p.v)), [], []
    mat = np.zeros(len(v), int)
    mat[p.t] = p.m[:, None]
    leather = p.mats.index('h_leather')

    def add(ring, n, k):
        """一個凸多邊形，轉到朝 n 的那一面。朝下的（肚子底下）看不到，不留。"""
        a = np.cross(v[ring[1]] - v[ring[0]], v[ring[2]] - v[ring[0]])
        if n[2] > -.5:
            ring = ring if a @ n > 0 else ring[::-1]
            t.extend([ring[0], ring[i], ring[i + 1]] for i in range(1, len(ring) - 1))
            m.extend([k] * (len(ring) - 2))

    blocks = [np.where(label == k)[0] for k in np.unique(label[p.t])]
    belts = [i for i in blocks if mat[i[0]] == leather and len(i) != 8 and (near or np.linalg.norm(p.v[i[0]] - p.v[i[3]]) > .03)]      # 八個點的是銅扣中間的皮
    mid, out = [], []
    for ids in belts:
        r = ids.reshape(-1, 4)      # 一圈四個點：0、3 朝外，1、2 貼著馬
        n = p.v[r[:, 0]] - p.v[r[:, 1]]
        n /= np.linalg.norm(n, axis=1)[:, None]
        c = (p.v[r[:, 0]] + p.v[r[:, 3]]) / 2
        mid.append(c); out.append(n)
        v[r[:, 0]] += n * lift; v[r[:, 3]] += n * lift
        ends = {frozenset(e) for f in p.t[np.isin(p.t[:, 0], ids)] for e in zip(f, np.roll(f, 1))}
        loop = frozenset((r[0, 0], r[-1, 0])) in ends or frozenset((r[0, 0], r[-1, 3])) in ends      # 頭尾接起來的一圈
        s = few(np.r_[c, c[:1]] if loop else c, tol)
        for a, b in zip(s, s[1:]):
            b %= len(r)
            add([r[a, 0], r[a, 3], r[b, 3], r[b, 0]], (n[a] + n[b]) / 2, leather)
    mid, out = np.concatenate(mid), np.concatenate(out)
    for ids in blocks if near else ():
        if any(ids is b for b in belts):
            continue
        c = p.v[ids].mean(0)
        n = out[np.linalg.norm(mid - c, axis=1).argmin()]      # 壓在哪條皮帶上就跟著它朝外
        d = p.v[ids] - c
        flat = d - (d @ n)[:, None] * n
        x = flat[0] / np.linalg.norm(flat[0])
        y = np.cross(n, x)
        ring = list(dict.fromkeys(int((flat @ (x * math.cos(a) + y * math.sin(a))).argmax()) for a in np.arange(6) * math.pi / 3))
        v[ids[ring]] = c + flat[ring] + n * ((d @ n).max() + lift + .004)
        add([ids[i] for i in ring], n, mat[ids[0]])
    return Piece(name, v, np.array(t), np.array(m), p.mats, p.c, p.w)


def horse(folder, blend, names, move=None):
    """馬身是一整片蒙皮，照權重切成身體、頸、四條腿的上下段。交界的三角形兩邊都留，轉動時才不會裂開。"""
    bones, got = load(folder, blend, names)
    mv = move or Matrix.Identity(4)
    def at(b): return game(mv @ bones[b][0])
    zones = [(NECK, ['neck1', 'neck2', 'head'], (*at('neck1'), 0))]
    for up, low, a, b, hip, knee in HORSE_PARTS.values():
        j, k = at(hip), at(knee)
        x = k[0] * .6 + j[0] * .4      # 後腿的飛節在髖的後面，關節取中間，彎起來兩段才接得上
        zones += [(up, a, (x, j[1], j[2], 0)), (low, b, (x, j[1], j[2], j[1] - k[1]))]
    out = []
    got = [q for p in got for q in ([p] if p.name != 'Harness' else [straps(p, 'HarnessNear', .005, .008, True), straps(p, 'HarnessFar', .012, .014, False)])]
    for p in got:
        share = np.array([sum((p.w[b] for b in z[1] if b in p.w), np.zeros(len(p.v))) for z in zones])
        for i, (part, bs, joint) in enumerate(zones):
            if part in (LEG_A, LEG_B):      # 大腿根和肩膀大半算身體，只有往下的部分會擺
                top = [p.w.get(b, 0) for b in bs[:1]]
                share[i] -= .75 * np.asarray(top[0])
        if p.name in ('HarnessNear', 'HarnessFar'):      # 皮帶只分頸和身體，跟著腿切開會斷成幾截
            share[1:] = 0
        rest = 1 - share.sum(0)
        if 'Tail' in p.name:      # 尾巴和頸同一個代號，著色器看關節在前還是在後分辨，跑起來會往後飄
            rest, share[0] = np.zeros(len(p.v)), 1
        mv3 = np.array(mv)
        v = p.v @ mv3[:3, :3].T + mv3[:3, 3]
        for s, part, joint in [(rest, BODY, (0, 0, 0, 0))] + [(share[i], z[0], (*at('tail1'), 0) if i == 0 and 'Tail' in p.name else z[2]) for i, z in enumerate(zones)]:
            keep = (s[p.t].max(1) > .22) if p.name == 'Horse' else (s[p.t].mean(1) > .5)
            if keep.sum() < 4:
                continue
            q = Piece(p.name, v, p.t[keep], p.m[keep], p.mats, p.c, {})
            q.part, q.joint = part, joint
            out.append(q)
    return out, {b: mv @ h for b, (h, _) in bones.items()}


def outward(p, x, y):
    """哪些三角形背對 (x, y)。袍襬是裡外兩層薄布，減面後裡層會穿到外層外面，自己擋住自己的光，看起來像破洞，所以只留朝外的那層。"""
    a = p.v[p.t]
    n, at = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), a.mean(1) - (x, y, 0)
    return (n * at)[:, :2].sum(1) > 0      # 這裡還是 Blender 的座標，z 朝上


def hull(p, target):
    """用包住整個零件的凸殼代替它，減到 target 面。回傳 (頂點, 三角形, 材質, 顏色)，顏色取整個零件的平均。"""
    bm = bmesh.new()
    for q in p.v[np.unique(p.t)]:
        bm.verts.new(q)
    bmesh.ops.convex_hull(bm, input=bm.verts[:], use_existing_faces=False)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    used = {q: i for i, q in enumerate(dict.fromkeys(q for f in bm.faces for q in f.verts))}      # 包在裡面的點不要
    v, t = np.array([q.co for q in used]), np.array([[used[q] for q in f.verts] for f in bm.faces])
    bm.free()
    a = p.v[p.t]
    size = np.linalg.norm(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), axis=1)
    color = (p.c[p.t].mean(1) * size[:, None]).sum(0) / size.sum()
    return reduce(v, t, np.full(len(t), np.bincount(p.m, size).argmax()), np.tile(color, (len(v), 1)), target)


def chariot(folder):
    all_ = []
    bones, got = load(folder, 'chariot', ['Axle_Low', 'Box_Near', 'Box_Mid', 'Box_Far', 'Pole_Low', 'Reins', 'Wheel_Near.L', 'Wheel_Near.R', 'Wheel_Far.L', 'Wheel_Far.R'])
    for p in got:
        p.joint = (0, 0, 0, 0)
        if p.name.startswith('Wheel'):
            p.part, p.joint = WHEEL, (*game(bones['wheel.' + p.name[-1]][0]), 0)
    seat, hitch = {s: bones['seat.' + s][0] for s in 'LCR'}, {s: bones['hitch.' + s][0] for s in 'LR'}
    floor = seat['C'].z
    all_ += got
    # 傘蓋：遠看靠它認出是哪一國的戰車
    y, top = seat['C'].y + .30, floor + 2.35
    for p in (lathe('Canopy', [(-.02, .98), (.05, .97), (.30, .02)], (0, 0, 1), (0, y, top), 'x_cloth', (.5, .5, .5), 'root', 16),
              lathe('Canopy_Under', [(.24, .02), (-.03, .95)], (0, 0, 1), (0, y, top), 'x_dark', (.5, .5, .5), 'root', 16),
              lathe('Canopy_Rim', [(-.13, .985), (-.02, 1.0), (.03, .985), (.06, .93)], (0, 0, 1), (0, y, top), 'x_trim', (.5, .5, .5), 'root', 16),      # 上緣收進傘面底下，從上面看才沒有縫
              lathe('Canopy_Pole', [(floor - top, .024), (.29, .022), (.305, .045), (.35, .001)], (0, 0, 1), (0, y, top), 'wood', (.19, .10, .05), 'root', 6)):
        p.joint = (0, 0, 0, 0)
        all_.append(p)
    crowns = []
    base = TRUNK + ARMS + LEGS + SKIRT + SHOULDER + ['Foot.L', 'Foot.R', 'Helmet']
    for side, head, pose, more in (('L', 'Head_C', lambda b: aim_nu(stand(b, 5, 8)), ['Quiver', 'Quiver_Strap', 'Crossbow']),
                                   ('C', 'Head_B', lambda b: drive(stand(b, 5, 8)), []),
                                   ('R', 'Head_A', lambda b: hang(pole(stand(b)), 1), ['Long_Ji'])):
        right, left = {'L': (SHOOT, SHOOT), 'C': (BODY, BODY), 'R': (THRUST, BODY)}[side]
        names = [n for n in base if n not in ('Foot.L', 'Foot.R')] + FEET + [head] + more
        if side == 'L':
            names = [n for n in names if n not in SHOULDER + ['Helmet']] + ['Hair']
        got, crown, _ = person(folder, 'bu_zu', names, pose, right, left, True, Matrix.Translation(seat[side]), {'Long_Ji': lambda p: longer(p, .45)})
        for p in got:      # 三個人站在車廂裡，中、遠兩級先換成減得下去的樣子，省下的面數分給看得到的地方
            p.more = 1.7
            if base_name(p.name) == 'Foot':      # 草鞋是編的，六隻腳最少也要九百面；站在車廂裡看不到細節，三級都換成鞋形的殼
                (p.v, p.t, p.m, p.c), p.whole = hull(p, 20), True
            elif p.name in SKIRT:
                out, cloth = outward(p, seat[side].x, seat[side].y), np.array([m.startswith('robe') for m in p.mats])[p.m]
                p.far = p.v, p.t[out], p.m[out], p.c
                p.t, p.m = p.t[out | ~cloth], p.m[out | ~cloth]      # 近看的甲片照舊，只收掉布的裡層
            elif p.name in SHOULDER:      # 一圈細金邊，減面後會變成翹出去的刺
                on = np.array(p.mats)[p.m] != 'bz_rim'
                p.far = p.v, p.t[on], p.m[on], p.c
            elif p.name == 'Hair':      # 髮髻是五圈細髮，減面後會和頭斷開，浮在半空，換成一個實心殼
                knot = islands(p.t, len(p.v))[p.t[:, 0]]
                low = np.full(len(p.v), 9.0)
                np.minimum.at(low, knot, p.v[p.t][:, :, 2].min(1))
                knot = low[knot] > p.v[:, 2].max() - .10
                bun = Piece('Bun', p.v, p.t[knot], p.m[knot], p.mats, p.c, p.w)
                bun.part, bun.joint = p.part, p.joint
                (bun.v, bun.t, bun.m, bun.c), bun.whole = hull(bun, 24), True
                p.t, p.m, p.near, p.more = p.t[~knot], p.m[~knot], 2.4, 4
                all_.append(bun)
            elif p.name == 'Torso_Chest':
                p.near = 2.6
        all_ += got
        crowns.append(crown)
    gap = abs(hitch['L'].x - hitch['R'].x)
    for x, y in ((hitch['L'].x, hitch['L'].y), (hitch['R'].x, hitch['R'].y), (hitch['L'].x + gap * 1.02, hitch['L'].y + .22), (hitch['R'].x - gap * 1.02, hitch['R'].y + .22)):
        all_ += horse(folder, 'horse', ['Horse', 'Harness', 'HarnessPad', 'Mane', 'Tail'], Matrix.Translation((x, y, 0)))[0]
    return all_, crowns


def split_cap(got):
    """皮帽八成五的三角形是一千多撮短毛，和帽殼一起減面會把帽殼減光。拆成帽殼、毛邊、短毛三件各自減，短毛每五撮留一撮。"""
    cap = next(p for p in got if p.name == 'ZhaoCap')
    weld = np.unique(np.round(cap.v / .0004).astype(int), axis=0, return_inverse=True)[1].ravel()
    block = islands(weld[cap.t], weld.max() + 1)[weld[cap.t[:, 0]]]
    ids, at, size = np.unique(block, return_inverse=True, return_counts=True)
    is_fur = np.array([m == 'fur' for m in cap.mats])[cap.m]
    tuft = is_fur & (size[at] < 100)
    for name, keep in (('ZhaoFur', is_fur & ~tuft), ('ZhaoTuft', tuft & (at % 5 == 0))):
        got.append(Piece(name, cap.v, cap.t[keep], cap.m[keep], cap.mats, cap.c, cap.w))
    cap.t, cap.m = cap.t[~is_fur], cap.m[~is_fur]


def thin(got):
    """毛皮是一千多撮、纓是幾十根絲，每一撮每一根都是獨立的，一起減面會碎掉。抽稀：毛八撮留一撮；纓近的四根留一根、遠的十二根留一根，再加粗補回分量。"""
    for p in list(got):
        if p.name in ('ZhaoFur', 'ZhaoTuft'):
            continue
        name = np.array(p.mats)[p.m]
        furry, silk = np.isin(name, ['yan_fur', 'h_fleece']), name == 'jg_tassel'
        if not furry.any() and not silk.any():
            continue
        label, before = islands(p.t, len(p.v))[p.t[:, 0]], len(got)
        if furry.any():
            weld = np.unique(np.round(p.v / .0002).astype(int), axis=0, return_inverse=True)[1].ravel()
            g, at, size = np.unique(islands(weld[p.t], weld.max() + 1)[weld[p.t[:, 0]]], return_inverse=True, return_counts=True)
            tuft = furry & (size[at] < 100)
            got.append(Piece('Fur_' + p.name, p.v, p.t[furry & ~tuft], p.m[furry & ~tuft], p.mats, p.c, p.w))      # 毛邊的底，和衣服分開減
            got.append(Piece('Tuft_' + p.name, p.v, p.t[tuft & (at % 8 == 0)], p.m[tuft & (at % 8 == 0)], p.mats, p.c, p.w))
        if silk.any():
            strands = np.unique(label[silk])
            for tag, step, fat in (('TasselNear', 4, 1.9), ('TasselFar', 12, 4.5)):
                v, keep = p.v.copy(), strands[::step]
                for g in keep:
                    q = np.unique(p.t[label == g])
                    ring = q[:len(q) // 4 * 4].reshape(-1, 4)      # 一根絲是一圈四個點串起來的管子
                    mid = v[ring].mean(1, keepdims=True)
                    v[ring] = mid + (v[ring] - mid) * fat
                on = silk & np.isin(label, keep)
                got.append(Piece(tag, v, p.t[on], p.m[on], p.mats, p.c, p.w))
        for q in got[before:]:      # 跟著原來的部位動
            q.home, q.part, q.joint = p.name, p.part, p.joint
        rest = ~furry & ~silk
        p.t, p.m = p.t[rest], p.m[rest]
    got[:] = [p for p in got if len(p.t)]


def stirrups(beast, man, bones):
    """馬鐙從鞍側的掛點轉到腳下。"""
    for s, x in ((1, 'L'), (-1, 'R')):
        boot = next(p for p in man if p.name == 'CavBoot.' + x)
        low = boot.v[boot.v[:, 2] < boot.v[:, 2].min() + .03]
        sole, hang_at, iron = Vector(low.mean(0)), bones['stirrup.' + x], next(p for p in beast if p.name == 'Stirrup.' + x)
        rest, want = Vector((s * .10, .01, -.49)), sole - hang_at
        k = want.length / rest.length
        m = np.array(rest.rotation_difference(want).to_matrix())
        o = np.array(hang_at)
        iron.v = o + (iron.v - o) @ m.T * k
        print('馬鐙', x, '長度要乘', round(k, 2), flush=True)


def yan_rider(folder, pose):
    """燕國北騎：人和馬都是原作專屬的。原作拿弓，遊戲裡是衝鋒的重騎，手上照舊是矛。"""
    beast, bones = horse(folder, 'horse_yan', ['Horse', 'Mane', 'Tail', 'Saddle', 'SaddlePad', 'Tack', 'WrapTail', 'YanTack', 'YanTailTie', 'YanPack', 'Stirrup.L', 'Stirrup.R'])
    thin(beast)
    for p in beast:      # 這匹馬是深褐色，不跟著國家的馬色染
        p.mats = ['yan_horse' if m == 'skin_horse' else m for m in p.mats]
    man, _, _ = person(folder, 'bu_zu', BUZU + BOOTS + BRACER + ['Quiver', 'Scabbard', 'Sword', 'Spear'] + YAN, pose, THRUST, BODY, True, Matrix.Translation(bones['saddle']), edit={'Spear': lambda p: longer(p, .35)}, mounted=True)
    stirrups(beast, man, bones)
    return beast + man, []


def general_rider(folder, names, pose, remap):
    """主將和他的親衛：黑漆甲是本色，袍、領巾、披風照國家染。冑上有自己的飾物，不記頭頂。馬照舊是披甲馬。"""
    got, _ = rider(folder, True, RIDER + SHOULDER + BRACER + ['Helmet', 'Scabbard', 'Sword', 'Mao_Ying'] + names, pose, THRUST, BODY)
    recolor([p for p in got if p.name not in HORSE_GEAR], remap)
    if 'JiangTails' in names:
        pheasant(got, 'JiangTails')
    return got, []


HORSE_GEAR = {'Horse', 'Tail', 'Saddle', 'SaddlePad', 'Tack', 'Chamfron', 'Crinet', 'Crupper', 'Peytral', 'WrapTail', 'Mane'}


def zhao_rider(folder, pose):
    """趙國騎射：人和馬都是原作專屬的，零件照原作 bu_zu_units.json 的清單。皮帽是自己的，不記頭頂，遊戲就不加頭飾。"""
    beast, bones = horse(folder, 'horse_riding', ['Horse', 'Mane', 'Tail', 'Saddle', 'SaddlePad', 'Tack', 'WrapTail'])
    man, _, _ = person(folder, 'bu_zu', ZHAO, pose, SHOOT, SHOOT, True, Matrix.Translation(bones['saddle']), mounted=True)
    return beast + man, []


def rider(folder, armored, names, pose, right, left, **more):
    """鞍具只有披甲馬的檔案裡有；輕騎拿掉馬甲，鬃毛從另一個檔案借（馬身相同）。"""
    beast, bones = horse(folder, 'horse_armored', ['Horse', 'Tail', 'Saddle', 'SaddlePad', 'Tack'] + (['Chamfron', 'Crinet', 'Crupper', 'Peytral', 'WrapTail'] if armored else []))
    if not armored:
        beast += horse(folder, 'horse', ['Mane'])[0]
    man, crown, _ = person(folder, 'bu_zu', names, pose, right, left, True, Matrix.Translation(bones['saddle']), mounted=True, **more)
    print('鞍', [round(x, 3) for x in game(bones['saddle'])], flush=True)
    return beast + man, [crown]


def round_shield(bones, got):
    s = next(p for p in got if p.name == 'Shield')
    x, c = s.v[:, 0].max(), s.v.mean(0)
    got.remove(s)
    o = (x, c[1], c[2])
    a = lathe('Round', [(-.045, .02), (-.045, .37), (-.01, .385), (.012, .37), (.012, .30)], (1, 0, 0), o, 'x_trim', (.5, .5, .5), 'prop.L', 24)
    b = lathe('Round', [(.012, .31), (.035, .15), (.040, .12)], (1, 0, 0), o, 'x_cloth', (.5, .5, .5), 'prop.L', 24)
    d = lathe('Round', [(.030, .125), (.065, .10), (.09, .05), (.095, .005)], (1, 0, 0), o, 'bronze', (.42, .27, .09), 'prop.L', 16)
    got += [a, b]
    return d


def make(unit, folder):
    foot = BUZU + FEET + SKIRT
    sword = {'Long_Sword': lambda p: shorter(p, .80)}
    if unit == 'ji':
        names = [n for n in BUZU + SKIRT + SHOULDER + ['Foot.L', 'Foot.R', 'Helmet', 'Scabbard', 'Sword', 'RationBag', 'Ji_Halberd']]
        got, c, _ = person(folder, 'ji_bing', names, lambda b: hang(pole(stand(b)), 1), THRUST, OFF, edit={'Ji_Halberd': lambda p: longer(p, 1.25)})
        return got, [c]
    if unit == 'dao':
        got, c, _ = person(folder, 'bu_zu', foot + ['Helmet', 'Scabbard', 'Long_Sword'], lambda b: hang(blade(stand(b)), 1), CHOP, OFF, edit=sword)
        return got, [c]
    if unit == 'dun':
        got, c, _ = person(folder, 'bu_zu', foot + SHOULDER + ['Helmet', 'Scabbard', 'Long_Sword', 'Shield'], lambda b: shield(blade(stand(b))), CHOP, SHIELD, edit=sword)
        return got, [c]
    if unit == 'xijia':      # 楚國專屬的模型（bu_zu_units.json 的 chu_xijia），鉞戟換成劍和加大的盾。冑上有鹿角和長羽，不記頭頂，遊戲就不加頭飾
        big = {**sword, 'Shield': lambda p: p.v.__setitem__(slice(None), p.v.mean(0) + (p.v - p.v.mean(0)) * np.array((1, 1.18, 1.08)))}
        got, _, _ = person(folder, 'bu_zu', BUZU + FEET + SHOULDER + ['Helmet', 'Scabbard', 'Long_Sword', 'Shield'] + [n for n in QIN if n not in ('QinBrow', 'QinCollar')] + CHU, lambda b: shield(blade(stand(b))), CHOP, SHIELD, edit=big)
        recolor([p for p in got if p.name != 'Shield'], CHU_COLOR)
        chu_cloud(next(p for p in got if p.name == 'Torso_Chest'))
        return got, []
    if unit == 'jiji':      # 齊國專屬的模型（藍袍，bu_zu_units.json 的 qi_jiji_lan），短戟換成劍和圓盾。頭上有小冠和雉尾，不記頭頂
        got, _, _ = person(folder, 'bu_zu', BUZU + FEET + ['Pauldron.L', 'QinBracer.L', 'QinBracer.R', 'Quiver', 'Quiver_Strap', 'Scabbard', 'Long_Sword', 'Shield'] + LAN, lambda b: shield(blade(stand(b))), CHOP, SHIELD, edit=sword, extra=[round_shield])
        recolor(got, LAN_COLOR)
        pheasant(got)
        return got, []
    if unit == 'nu':
        got, c, _ = person(folder, 'bu_zu', foot + ['Hair', 'Scabbard', 'Quiver', 'Quiver_Strap', 'Crossbow', 'Bolt'], lambda b: aim_nu(stand(b)), SHOOT, SHOOT, extra=[load_nu])
        return nu_parts(got), [c]
    if unit == 'jinnu':      # 韓國專屬的模型（han_jinnu）。皮弁是自己的，不記頭頂
        got, _, _ = person(folder, 'bu_zu', BUZU + SKIRT + SHOULDER + BRACER + ['Wrap.L', 'Wrap.R', 'Quiver_Strap', 'Scabbard', 'Sword', 'Jin_Nu', 'Bolt'] + JINNU, lambda b: aim_nu(stand(b)), SHOOT, SHOOT, extra=[load_nu])
        recolor(got, HAN_COLOR)
        return nu_parts(got), []
    if unit == 'nublade':      # 近身時換上：弩背到身後、短劍拔出來（弩兵和勁弩都是同一把），劍鞘空著
        got, c, _ = person(folder, 'bu_zu', foot + ['Hair', 'Scabbard_Empty', 'Quiver', 'Quiver_Strap', 'Crossbow_Back', 'Sword_Hand'], lambda b: hang(blade(stand(b)), 1), CHOP, OFF)
        return got, [c]
    if unit == 'jinnublade':
        got, _, _ = person(folder, 'bu_zu', BUZU + SKIRT + SHOULDER + BRACER + ['Wrap.L', 'Wrap.R', 'Quiver_Strap', 'Scabbard_Empty', 'Jin_Nu_Back', 'Sword_Hand'] + JINNU, lambda b: hang(blade(stand(b)), 1), CHOP, OFF)
        recolor(got, HAN_COLOR)
        return got, []
    if unit == 'ruishi':      # 秦國銳士高辨識度版（qin_ruishi_hei），長鈹換成雙手長劍。束髮，不記頭頂
        got, _, _ = person(folder, 'bu_zu', BUZU + SKIRT + SHOULDER + BRACER + ['Wrap.L', 'Wrap.R', 'Ruishi_Scabbard', 'Ruishi_Scabbard_Far', 'Ruishi_Sword', 'Ruishi_Sword_Far'] + HEI, lambda b: hang(two_edge(stand(b)), 1), SWEEP, OFF)
        recolor(got, HEI_COLOR)
        return got, []
    if unit == 'qi':
        return rider(folder, True, RIDER + SHOULDER + ['Helmet', 'Scabbard', 'Quiver', 'CavBowcase', 'Long_Ji'], lambda b: rein(pole(sit(b))), THRUST, BODY, edit={'Long_Ji': lambda p: longer(p, .25)})
    if unit == 'beidi':
        return yan_rider(folder, lambda b: rein(pole(sit(b))))
    if unit == 'qishe':
        return zhao_rider(folder, lambda b: aim_bow(sit(b)))
    if unit == 'lead':
        return general_rider(folder, JIANG, lambda b: rein(pole(sit(b))), JIANG_COLOR)
    if unit == 'guard':
        return general_rider(folder, ['CavBowcase', 'Quiver', 'WeiqiTassel', 'WeiqiBelt', 'JiangScarf'], lambda b: rein(pole(sit(b))), WEIQI_COLOR)
    # 旗手：旗杆和旗由遊戲畫（Standard.cs 的 Grip 是旗杆的位置），兩隻手屬於身體，不跟著揮
    if unit == 'bearer':
        got, c, _ = person(folder, 'bu_zu', foot + SHOULDER + ['Helmet', 'Scabbard'], lambda b: grab(grab(stand(b), -1, (-.05, -.31, 1.36), (-.3, -.4, -.8, .4, -.9, .4)), 1, (-.05, -.31, 1.05), (.1, -.3, -1, -.6, -.9, 0)), BODY, BODY)
        return got, [c]
    if unit == 'bearerqi':
        return rider(folder, True, RIDER + SHOULDER + ['Helmet', 'Scabbard'], lambda b: rein(grab(sit(b), -1, (-.47, -.24, .50), (-.5, -.4, -.8, -.1, -.9, .4))), BODY, BODY)
    if unit == 'che':
        return chariot(folder)
    raise SystemExit('沒有這個兵種：' + unit)


# ---------------------------------------------------------------- 換色

# 楚國犀甲：黑漆甲片、鎏金包邊，顏色照原作 chu_parts.py 的 CHU_REMAP（原作匯出時才換，.blend 裡還是共用的材質）。
# 這些是漆和金屬的本色，不隨國家染；衣和褲照樣染成衣色。顏色是線性值
CHU_COLOR = {'bz1': ('chu1', (.017, .015, .015)), 'bz2': ('chu2', (.013, .012, .013)), 'bz3': ('chu3', (.023, .018, .016)), 'bz_rim': ('chu_rim', (.330, .225, .080)),
             'helm_d': ('chu_helm', (.015, .013, .013)), 'bz_lace': ('chu_lace', (.150, .022, .016)), 'lacing': ('chu_back', (.019, .015, .014)), 'robe_hem': ('x_dark', None)}

# 齊國技擊：右袖、領、下襬的緣是絳紅，不隨國家染；袍和褲照樣染成衣色（qi_lan_parts.py 的 QILAN_REMAP）
LAN_RED = 'lan_red', (.205, .032, .032)
LAN_COLOR = {'robe_alt': LAN_RED, 'robe_col': LAN_RED, 'robe_hem': LAN_RED, 'lacq_blk': ('lan_black', (.022, .017, .015))}      # 小冠是黑漆，也不染


# 主將、親衛騎兵、秦銳士：黑漆甲、朱繩、赭紅甲緣是本色；袍照原作哪塊玄、哪塊朱，換成深衣色和衣色（jiang_parts.py 的 JIANG_REMAP、WEIQI_REMAP、HEI_REMAP）
JG = {'bz1': ('jg1', (.030, .028, .031)), 'bz2': ('jg2', (.024, .022, .025)), 'bz3': ('jg3', (.038, .035, .038)), 'bz_lace': ('jg_lace', (.300, .034, .028)), 'bz_rim': ('jg_rim', (.150, .055, .038)),
      'helm_d': ('jg_helm', (.036, .036, .040)), 'boot_l': ('jg_boot', (.024, .022, .022)), 'lacing': ('chu_back', (.026, .024, .025))}
JIANG_COLOR = {**JG, 'robe': ('jg_black', None), 'robe_alt': ('jg_black', None), 'robe_sk': ('jg_red', None), 'robe_col': ('jg_red', None), 'robe_hem': ('jg_trim', None)}
WEIQI_COLOR = {**JG, 'robe': ('jg_dred', None), 'robe_alt': ('jg_dred', None), 'robe_sk': ('jg_black', None), 'robe_col': ('jg_black', None), 'robe_hem': ('jg_red', None)}
HEI_COLOR = {**JG, **{m: ('jg_black', None) for m in ('robe', 'robe_alt', 'robe_sk', 'robe_col', 'robe_hem')}, 'wrap': ('rs_wrap', (.046, .044, .042))}
HAN_COLOR = {'robe_col': ('han_trim', None), 'robe_hem': ('han_trim', None)}


def recolor(got, table):
    """把零件的材質換成 table 裡的（名稱, 顏色），深淺照原本烘好的。顏色記在頂點上，兩種材質共用的頂點要先拆開。"""
    for p in got:
        if not any(m in table for m in p.mats):
            continue
        key, inv = np.unique(np.c_[p.t.ravel(), np.repeat(p.m, 3)], axis=0, return_inverse=True)
        p.v, p.c, p.t = p.v[key[:, 0]], p.c[key[:, 0]].copy(), inv.reshape(-1, 3)
        p.w = {b: w[key[:, 0]] for b, w in p.w.items()}
        for i, m in enumerate(p.mats):
            at = key[:, 1] == i
            if m in table and at.any():
                name, color = table[m]
                p.mats[i] = name
                if color:
                    lum = p.c[at] @ LUM
                    p.c[at] = np.clip((lum / max(lum.mean(), 1e-5)) ** .6, .4, 1.8)[:, None] * np.array(color)


def chu_cloud(p):
    """胸背的朱漆雲紋。原作畫在材質上，遊戲只有頂點色，所以先把那幾片甲細分（外形不變），再照原作 chu_parts.py 的 chu_cloud 同樣的公式上色。"""
    def near(q):
        return np.any([np.hypot(np.abs(q[..., 0]) - x, q[..., 2] - z) < r * 1.05 for x, z, r in CLOUD], axis=0)
    is_plate = np.array([m in PLATES for m in p.mats])
    for _ in range(2):
        a = p.v[p.t]
        n = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])
        size = np.linalg.norm(n, axis=1) / 2
        hit = is_plate[p.m] & near(np.stack([a[:, 0], a[:, 1], a[:, 2], a.mean(1), (a[:, 0] + a[:, 1]) / 2, (a[:, 1] + a[:, 2]) / 2, (a[:, 2] + a[:, 0]) / 2], 1)).any(1) & (size > 2.4e-5) & (np.abs(n[:, 1]) > size)
        if not hit.any():
            break
        t = p.t[hit]
        edge, mid = np.unique(np.sort(np.stack([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]], 1).reshape(-1, 2), 1), axis=0, return_inverse=True)
        mid = mid.reshape(-1, 3) + len(p.v)
        p.v, p.c = np.r_[p.v, p.v[edge].mean(1)], np.r_[p.c, p.c[edge].mean(1)]
        new = np.concatenate([np.c_[t[:, 0], mid[:, 0], mid[:, 2]], np.c_[mid[:, 0], t[:, 1], mid[:, 1]], np.c_[mid[:, 2], mid[:, 1], t[:, 2]], mid])
        p.t, p.m = np.r_[p.t[~hit], new], np.r_[p.m[~hit], np.tile(p.m[hit], 4)]
    # 顏色跟著材質，不記在頂點上，頂點焊起來時才不會糊掉
    mid, plate = p.v[p.t].mean(1), is_plate[p.m] & near(p.v[p.t].mean(1))
    red = np.zeros(len(mid), bool)
    for x, z, r in CLOUD:
        a, b = np.abs(mid[:, 0]) - x, mid[:, 2] - z
        d = np.hypot(a, b)
        red |= (np.sin(d * 170 - np.arctan2(b, a) * 2) > .4) & (d < r * .8) | (d > r * .88) & (d < r * 1.02)
    p.mats.append('chu_cloud')
    p.m[plate & red] = len(p.mats) - 1
    print('雲紋', int(plate.sum()), int((plate & red).sum()), flush=True)


def pheasant(got, source='JijiLanTails'):
    """雉尾：原作一根是幾十段各自獨立的薄片，Decimate 會把每段打碎，所以照原本的段落取兩側的邊，連成一條帶子。近的每段都留（橫斑是一深一淺），遠的四段併一段。"""
    p = next(p for p in got if p.name == source)
    got.remove(p)
    label = islands(p.t, len(p.v))
    kind = {label[t[0]]: p.mats[m] for t, m in zip(p.t, p.m)}
    for name, step in (('TailNear', 1), ('TailFar', 4)):
        v, t, m = [], [], []
        for side in (1, -1):
            blocks = [np.flatnonzero(label == g) for g in sorted(kind) if kind[g] != 'quill']
            blocks = [b for b in blocks if p.v[b].mean(0)[0] * side > 0]
            cuts, dark = [], []
            for b in blocks + [blocks[-1][::-1]]:      # 每段開頭的截面是六個點，取離最遠的兩點當兩側的邊；最後補上末端
                q = p.v[b[:6]]
                i, j = np.unravel_index(np.linalg.norm(q[:, None] - q[None], axis=2).argmax(), (6, 6))
                e = [q[i], q[j]]
                if cuts and np.linalg.norm(e[0] - cuts[-1][0]) > np.linalg.norm(e[1] - cuts[-1][0]):
                    e.reverse()
                cuts.append(e)
            dark = [kind[label[b[0]]] == 'pheasant_d' for b in blocks]
            keep = list(range(0, len(blocks), step)) + [len(blocks)]
            for back in (0, 1):
                o = len(v)
                for a, b in [cuts[k] for k in keep]:
                    n = np.array((0, .0015 * back, 0))      # 兩面分開一點，焊接頂點時才不會併在一起
                    v += [a + n, b + n]
                for k in range(len(keep) - 1):
                    a, b, c, d = o + 2 * k, o + 2 * k + 1, o + 2 * k + 2, o + 2 * k + 3
                    t += [(a, c, b), (b, c, d)] if back else [(a, b, c), (b, d, c)]
                    m += [int(step == 1 and dark[k])] * 2
        q = solid(name, v, t, 'pheasant', (.4, .275, .135), 'head')
        q.mats, q.m, q.joint, q.part = ['pheasant', 'pheasant_d'], np.array(m), p.joint, p.part
        got.append(q)
        print(name, len(t), flush=True)


WHOLE = {'TailNear', 'TailFar', 'Nu_String', 'Nu_Bolt', 'Box_Near', 'Box_Mid', 'Box_Far', 'Wheel_Near', 'Wheel_Far', 'Axle_Low', 'Pole_Low', 'HarnessNear', 'HarnessFar',
         'Canopy', 'Canopy_Under', 'Canopy_Rim', 'Canopy_Pole', 'Ruishi_Sword', 'Ruishi_Sword_Far', 'Ruishi_Scabbard', 'Ruishi_Scabbard_Far'}      # 已經簡化好的，不再減面
PAINT = {'chu_cloud': (.200, .018, .013), 'pheasant': (.330, .220, .105), 'pheasant_d': (.060, .036, .022),
         'rs_edge': (.500, .515, .535), 'rs_steel': (.185, .200, .225), 'rs_ridge': (.062, .070, .084), 'rs_far': (.330, .345, .370), 'rs_bronze': (.240, .152, .055),
         'rs_cord': (.105, .013, .011), 'rs_grip': (.030, .018, .014), 'rs_lacq': (.026, .019, .019)}      # 顏色直接給定的材質；rs_ 是秦銳士的劍和鞘，和 art-source 的 ruishi_sword.py 同一組顏色
CLOUD = (.062, 1.307, .046), (.050, 1.220, .036)      # 渦卷的 |x|、高度、半徑

# ---------------------------------------------------------------- 減面

FOOT = [dict(tris=11000, face=4600, faces=3), dict(tris=3000, face=1300, faces=3), dict(tris=1180, face=70, faces=3)]
MOUNT = [dict(tris=20000, face=4000, faces=3), dict(tris=5600, face=900, faces=3), dict(tris=2100, face=60, faces=3)]
CAR = [dict(tris=26150, face=6000, faces=1), dict(tris=8950, face=1200, faces=1), dict(tris=2900, face=180, faces=1)]
SKIP = [{'TailFar', 'TasselFar', 'Box_Mid', 'Box_Far', 'Wheel_Far', 'HarnessFar', 'Ruishi_Sword_Far', 'Ruishi_Scabbard_Far'}, {'Ruishi_Sword', 'Ruishi_Scabbard', 'TailFar', 'TasselNear', 'Box_Near', 'Box_Far', 'Wheel_Far', 'Reins', 'HarnessNear', 'ZhaoTuft', 'JiangJade'},
        {'Ruishi_Sword', 'Ruishi_Scabbard', 'TailNear', 'TasselNear', 'Box_Near', 'Box_Mid', 'Wheel_Near', 'Nu_String', 'Nu_Bolt', 'JiangJade', 'JiangCuff', 'JiangBelt', 'WeiqiBelt', 'RuishiBelt', 'RuishiWrap', 'JinnuSash', 'JinnuGuard', 'YanTailTie', 'YanTack', 'YanBelt', 'Stirrup', 'Fur_YanTack', 'Fur_YanBootFur', 'JijiLanFlap_Front', 'JijiLanFlap_Back', 'ZhaoTuft', 'Fingers', 'Thumb', 'Quiver_Strap', 'Sword', 'Reins', 'QinBrow', 'Tack', 'WrapTail', 'HarnessNear', 'HarnessFar'}]
WEIGHT = [
    dict(RuishiHair=1.5, JinnuCap=1.6, YanCap=1.8, JiangCape=1.4, JiangCrest=1.4, Mao_Ying=1.4, Jin_Nu=1.5, Jin_Nu_Back=1.5, JijiLanHair=1.5, JijiLanCrown=1.4, ChuPlume=1.6, ChuAntlers=2, ChuCrest=1.5, Fingers=1.6, Thumb=1.5, Hand=1.2, Helmet=2, ZhaoCap=2, Long_Sword=2, Crossbow=1.5, Crossbow_Back=1.5, Horse=2.2, Tail=.6, Mane=.6, Foot=.7, Harness=1.6),
    dict(RuishiHair=1.6, JinnuCap=1.8, YanCap=2, Fur_YanCap=1.4, JiangCape=1.3, JiangCrest=1.4, Mao_Ying=1.6, Jin_Nu=1.5, Jin_Nu_Back=1.5, JijiLanHair=1.6, ChuPlume=1.4, ChuAntlers=2, Fingers=.35, Thumb=.3, Hand=.5, Helmet=2, Torso_Chest=1.4, ZhaoTorso=1.4, ZhaoCap=2, Long_Sword=1.6, Crossbow=1.5, Crossbow_Back=1.5, Horse=2.6, Tail=.5, Mane=.5, Foot=.5, Wrap=.6, Tack=.5, Hips_Belt=.5, RationBag=.4, Scabbard=.6),
    dict(RuishiHair=2, JinnuCap=2.2, YanCap=2.2, Fur_YanCap=2, Fur_YanFur=1.6, JiangCape=1.6, JiangCrest=1.6, Mao_Ying=1.8, Jin_Nu=1.6, Jin_Nu_Back=1.6, JijiLanHair=2, JijiLanSkirt=2.5, ChuPlume=1.6, ChuAntlers=1.6, Helmet=2.4, Hair=1.6, Torso_Chest=2.6, ZhaoTorso=2.6, ZhaoCap=2.2, UpperArm=1.4, Hand=.4, Horse=3.2, Tail=.5, Mane=.5, Foot=.9, Wrap=.6, Hips_Belt=.4, RationBag=.4, Scabbard=.4, Long_Sword=1.6),
]


def base_name(n):
    return n[:-2] if n[-2:] in ('.L', '.R') else n


def islands(t, n):
    """每個頂點屬於哪一塊（頂點互相連著的算同一塊）。"""
    label = np.arange(n)
    while True:
        low = label[t].min(1)
        new = label.copy()
        for k in range(3):
            np.minimum.at(new, t[:, k], low)
        if (new == label).all():
            return label
        label = new


def big_only(v, t, m, size):
    """遠處看不到的小零件（鉚釘、繩結）直接拿掉，不然減面減不下去。"""
    label = islands(t, len(v))
    g, at = np.unique(label[t[:, 0]], return_inverse=True)
    lo, hi = np.full((len(g), 3), 1e9), np.full((len(g), 3), -1e9)
    np.minimum.at(lo, at, v[t].min(1))
    np.maximum.at(hi, at, v[t].max(1))
    keep = (np.linalg.norm(hi - lo, axis=1) > size)[at]
    return t[keep], m[keep]


def fronts(p):
    """甲片：每片只留朝外的一面。一片是頂點互相連著的一塊。"""
    is_plate = np.array([m in PLATES for m in p.mats])[p.m]
    if not is_plate.any():
        return p.t, p.m
    t = p.t[is_plate]
    label = islands(t, len(p.v))
    a, b, c = p.v[t[:, 0]], p.v[t[:, 1]], p.v[t[:, 2]]
    n = np.cross(b - a, c - a)
    area = np.linalg.norm(n, axis=1)
    n /= np.maximum(area, 1e-12)[:, None]
    mid, used = (a + b + c) / 3, np.unique(p.t)
    out = mid - p.v[used].mean(0)
    score = area * (np.einsum('ij,ij->i', n, out) > 0)
    group, keep = label[t[:, 0]], np.zeros(len(t), bool)
    order = np.lexsort((-score, group))
    first = np.r_[True, group[order][1:] != group[order][:-1]]
    best = dict(zip(group[order][first], order[first]))
    lead = np.array([best[g] for g in group])
    keep = np.einsum('ij,ij->i', n, n[lead]) > .97
    return np.r_[t[keep], p.t[~is_plate]], np.r_[p.m[is_plate][keep], p.m[~is_plate]]


def reduce(v, t, m, c, target, weld=.0004):
    """用 Blender 的 Decimate 減面，回傳 (頂點, 三角形, 材質, 顏色)。"""
    if len(t) == 0:
        return v, t, m, c
    used, inv = np.unique(t, return_inverse=True)
    v, c, t = v[used], c[used], inv.reshape(-1, 3)
    me = bpy.data.meshes.new('t')
    me.vertices.add(len(v)); me.vertices.foreach_set('co', v.ravel())
    me.loops.add(len(t) * 3); me.loops.foreach_set('vertex_index', t.ravel())
    me.polygons.add(len(t)); me.polygons.foreach_set('loop_start', np.arange(len(t)) * 3)
    me.polygons.foreach_set('material_index', m)
    a = me.color_attributes.new('Bake', 'FLOAT_COLOR', 'POINT')
    a.data.foreach_set('color', np.c_[c, np.ones(len(c))].ravel())
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=weld)      # 頂點拆開的零件不焊起來減不了面
    bm.to_mesh(me)
    bm.free()
    for _ in range(3):
        n = len(me.polygons)
        if n <= target * 1.08:
            break
        o = bpy.data.objects.new('t', me)
        bpy.context.scene.collection.objects.link(o)
        d = o.modifiers.new('d', 'DECIMATE')
        d.ratio, d.use_collapse_triangulate = target / n, True
        new = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me)
        me = new
        if len(me.polygons) > n * .97:
            break
    me.calc_loop_triangles()
    n, k = len(me.vertices), len(me.loop_triangles)
    v, t, m, c = np.empty(n * 3), np.empty(k * 3, int), np.empty(k, int), np.empty(n * 4)
    me.vertices.foreach_get('co', v); me.loop_triangles.foreach_get('vertices', t); me.loop_triangles.foreach_get('material_index', m)
    me.color_attributes['Bake'].data.foreach_get('color', c)
    bpy.data.meshes.remove(me)
    return v.reshape(-1, 3), t.reshape(-1, 3), m, c.reshape(-1, 4)[:, :3]


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


LUM = np.array((.2126, .7152, .0722))


def creased(t, n, weight, count):
    """平滑法線，但折角超過 90 度的兩面不互相平均。鬍鬚是薄薄一層，正反兩面一平均，法線就反了。"""
    corner, face = t.ravel(), np.repeat(np.arange(len(t)), 3)
    order, deg = np.argsort(corner, kind='stable'), np.bincount(corner, minlength=count)
    start = np.cumsum(deg) - deg
    out = np.zeros((len(corner), 3))
    for k in range(int(deg.max())):      # 每個角逐一看同一個頂點上的第 k 個面
        has = np.where(k < deg[corner])[0]
        other = face[order[start[corner[has]] + k]]
        near = (n[face[has]] * n[other]).sum(1) > 0
        out[has[near]] += weight[other[near]]
    return (out / np.maximum(np.linalg.norm(out, axis=1), 1e-12)[:, None]).reshape(-1, 3, 3)


def pack(v, t, m, c, mats, mean, part, joint, joints, smooth=False, paint=False):
    """寫成檔案裡的三角形。染色的只存深淺（128 是原色），不染的存加亮後的顏色：遊戲沒有反光，照原色會太暗。"""
    if len(t) == 0:
        return np.zeros(0, TRI)
    g = np.c_[-v[:, 1], np.maximum(v[:, 2], 0), -v[:, 0]]      # 減面後的輪緣可能凸到地面下
    p = g[t]
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    size = np.linalg.norm(n, axis=1)
    ok = size > 1e-9
    p, n, t, m = p[ok], (n[ok] / size[ok][:, None]), t[ok], m[ok]
    if smooth and paint:
        nn = creased(t, n, n * size[ok][:, None], len(g))
    elif smooth:
        vn = np.zeros_like(g)
        for k in range(3):
            np.add.at(vn, t[:, k], n * size[ok][:, None])
        vn /= np.maximum(np.linalg.norm(vn, axis=1), 1e-9)[:, None]
        nn = vn[t]
    else:
        nn = np.repeat(n[:, None], 3, 1)
    dye = np.array([DYE.get(x, NONE) for x in mats])[m]
    rgb = c[t] if paint else np.repeat(c[t].mean(1)[:, None], 3, 1)
    for i, x in enumerate(mats):
        if x in PAINT:
            rgb[m == i] = PAINT[x]
    gain = np.array([1.5 if x in SKIN or x in EYES else 1.9 for x in mats])[m]
    plain = srgb(rgb * gain[:, None, None])
    shade = np.clip((rgb @ LUM / np.array([mean[x] for x in mats])[m][:, None]) ** .6, .3, 1.7)
    color = np.where(dye[:, None, None] > 0, np.repeat((shade * .46)[:, :, None], 3, 2), plain)
    out = np.zeros(len(t), TRI)
    out['j'], out['d'] = joints.setdefault((part, *np.round(joint, 4)), len(joints)), dye
    out['v']['x'], out['v']['n'], out['v']['c'] = np.round(p * 1e4 / UNIT), np.round(nn * 127), np.round(np.clip(color, 0, 1) * 255)
    return out


UNIT = 2.0
TRI = np.dtype([('j', 'u1'), ('d', 'u1'), ('v', [('x', '<i2', 3), ('n', 'i1', 3), ('c', 'u1', 3)], 3)])


def seen(heads, cover):
    """臉被冑和衣領蓋住的三角形先丟掉。最遠那級減完才丟（見 far_face），所以把還沒丟的樣子和檢查的方法記在 h 上。"""
    trees = [BVHTree.FromPolygons([tuple(x) for x in p.v], [tuple(int(i) for i in x) for x in p.t]) for p in cover]
    dirs = [Vector((x, y, z)).normalized() for x in (-1, 0, 1) for y in (-1, 0, 1) for z in (-1, 0, 1) if x or y or z]

    def clear(p, n):
        return any(not any(t.ray_cast(p + d * .004, d, .4)[0] for t in trees) for d in dirs if d.dot(n) > .25)

    for h in heads:
        h.whole, h.clear = (h.t, h.m), clear
        beard = np.array([x.startswith('beard') for x in h.mats])[h.m]
        shell = h.t[beard], h.m[beard]      # 鬍鬚不剪：封閉的外殼剪出鋸齒邊以後減不了面，臉會多出好幾倍的三角形
        h.t, h.m = h.t[~beard], h.m[~beard]
        a, b, c = h.v[h.t[:, 0]], h.v[h.t[:, 1]], h.v[h.t[:, 2]]
        n = np.cross(b - a, c - a)
        n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
        mid = (a + b + c) / 3
        # 六萬個三角形逐一測太慢：先抽樣到兩公分的格子，同一格同一個結果
        key = np.c_[np.round(mid / .006), np.round(n)].astype(int)
        _, first, back = np.unique(key, axis=0, return_index=True, return_inverse=True)
        keep = np.array([clear(Vector(mid[i]), Vector(n[i])) for i in first])[back.ravel()]
        h.t, h.m = np.r_[h.t[keep], shell[0]], np.r_[h.m[keep], shell[1]]


def published(path):
    """讀回轉好的檔案：檔頭（到頭頂的位置為止）、關節表、每一級的身體。"""
    b = open(path, 'rb').read()
    assert b[:4] == b'WUZ5', path
    _, n = struct.unpack_from('<fi', b, 4)
    joints = [struct.unpack_from('<5f', b, 12 + 20 * i) for i in range(n)]
    at = 12 + 20 * n
    at += 4 + 16 * struct.unpack_from('<i', b, at)[0]
    head, (levels,) = b[:at], struct.unpack_from('<i', b, at)
    at, body = at + 4, []
    for _ in range(levels):
        faces, = struct.unpack_from('<i', b, at)
        at += 4
        for i in range(1 + faces):
            n, = struct.unpack_from('<i', b, at)
            if i == 0:
                body.append(np.frombuffer(b, TRI, n, at + 4))
            at += 4 + n * TRI.itemsize
    assert at == len(b), path
    return head, joints, body


def torso(rest, lod, li, mean, joints):
    """一級精細度裡臉以外的全部零件。"""
    todo = []
    for p in rest:
        b = base_name(p.name)
        if b in SKIP[li] or li and b.startswith('Tuft_'):
            continue
        v, t, m, c = (getattr(p, 'far', None) or (p.v, p.t, p.m, p.c)) if li else (p.v, *fronts(p), p.c)
        drop = {i for i, x in enumerate(p.mats) if (li and x in PLATES and ('lacing' in p.mats or 'chu_back' in p.mats)) or (x in CORDS and b not in WHOLE and not (li == 0 and x.endswith('_lace')))
                or (li and b.startswith('Chu') and x in ('chu_rim', 'quill', 'leather_dark')) or (li and b == 'JijiLanCrown' and x != 'lan_black')}      # 冑、領、腰帶上的鎏金細線，遠了看不到又減不下去
        if li and p.name in ('Crossbow', 'Jin_Nu', 'Crossbow_Back', 'Jin_Nu_Back'):
            drop |= {i for i, x in enumerate(p.mats) if x == 'leather_dark'}
        keep = ~np.isin(m, list(drop))
        t, m = t[keep], m[keep]
        if li and b.startswith(('JijiLanSkirt', 'JijiLanFlap')):      # 薄布有裡外兩層，減到很少面時會互相吃掉，遠的只留朝外那層
            a = v[t]
            n, at = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), a.mean(1)
            front = (n * at)[:, :2].sum(1) > 0      # 這裡還是 Blender 的座標，z 朝上
            t, m = t[front], m[front]
        if li and len(t) and b != 'JijiLanCrown':
            t, m = big_only(v, t, m, .05 if li == 1 else .13)
        if len(t) < 2:
            continue
        a = v[t]
        size = np.linalg.norm(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0]), axis=1).sum() / 2
        plate = np.array([x in PLATES for x in p.mats])[m] if li == 0 else np.zeros(len(m), bool)
        todo.append((p, v, t, m, c, plate, size ** .5 * WEIGHT[li].get(b, 1) * getattr(p, 'more' if li else 'near', 1)))
    fixed = sum(int(x[5].sum()) for x in todo)
    room, w = lod['tris'] - min(fixed, lod['tris'] * .55), sum(x[6] for x in todo)
    squeeze = min(1, lod['tris'] * .55 / max(fixed, 1))
    body = []
    for p, v, t, m, c, plate, k in todo:
        chunks = [(t[~plate], m[~plate], max(6, int(room * k / w)))]
        if p.name in ('Crossbow', 'Jin_Nu', 'Crossbow_Back', 'Jin_Nu_Back') and li == 0:      # 弩身上纏的皮繩很碎，一起減面會把弩身的額度吃光。近看才留，遠了不要
            wrap = np.array([x == 'leather_dark' for x in p.mats])[m]
            chunks = [(t[~wrap], m[~wrap], 380), (t[wrap], m[wrap], 240)]
        if plate.any():
            chunks.append((t[plate], m[plate], max(4, int(plate.sum() * squeeze))))
        for tt, mm, n in chunks:
            if len(tt):
                n = len(tt) if base_name(p.name) in WHOLE or getattr(p, 'whole', False) else n
                v2, t2, m2, c2 = reduce(v, tt, mm, c, n, .006 if li and p.name.startswith('JijiLanSkirt') else .0004)      # 袍襬不先併點，少於一百面時整片會被吃掉
                body.append(pack(v2, t2, m2, c2, p.mats, mean, p.part, p.joint, joints, smooth=p.name in ('Horse',) and li < 2))
    body = np.concatenate(body)
    body['v']['c'] = np.clip(body['v']['c'] * (1, 1.1, 1.22)[li], 0, 255)      # 遠處只剩幾個像素，亮一點才分得出國家
    print(f'第 {li} 級的甲片 {fixed} 面', flush=True)
    return body


def convert(unit, folder, out, only_faces=False):
    LOOK[0] = FACES.get(unit, 'ABC')
    path = os.path.join(out, unit + '.bytes')
    head, table, old = published(path) if only_faces else (None, [], None)
    pieces, crowns = make(unit, folder)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    lods = CAR if unit == 'che' else MOUNT if unit in ('qi', 'beidi', 'qishe', 'lead', 'guard', 'bearerqi') else FOOT
    heads, rest = [p for p in pieces if p.name.startswith('Head_')], [p for p in pieces if not p.name.startswith('Head_')]
    if unit == 'che':
        for h in heads:
            near = [p for p in rest if p.name in ('Helmet', 'Hair', 'Torso_Chest') and abs(p.v.mean(0)[0] - h.v.mean(0)[0]) < .2]
            seen([h], near)
    else:
        seen(heads, [p for p in rest if p.name in ('Helmet', 'Hair', 'JijiLanHair', 'Torso_Chest', 'ZhaoCap', 'ZhaoTorso', 'JinnuCap', 'YanCap', 'RuishiHair', 'RuishiCollar')])
    # 同一種材質的平均亮度，染色時當作 1
    total = {}
    for p in pieces:
        for i, m in enumerate(p.mats):
            q = p.t[p.m == i]
            if len(q):
                a = total.setdefault(m, [0, 0])
                a[0] += float((p.c[q] @ LUM).sum()); a[1] += q.size
    mean = {m: max(a / n, 1e-4) for m, (a, n) in total.items()}
    for m in [m for p in pieces for m in p.mats]:
        mean.setdefault(m, 1)
    neck = next(((p.part, p.joint) for p in rest if p.part == RIDER_BODY), (BODY, (0, 0, 0, 0)))
    joints, blocks = {}, []
    if old:
        joints[(neck[0], *np.round(neck[1], 4))] = next(i for i, j in enumerate(table) if j[0] == neck[0] and np.allclose(j[1:], neck[1], atol=2e-3))      # 臉跟著原檔的脖子
    for li, lod in enumerate(lods):
        body = old[li] if old else torso(rest, lod, li, mean, joints)
        faces = [np.concatenate([face(h, lod['face'] // (len(heads) if unit == 'che' else 1), li, mean, joints, *neck) for h in group])
                 for group in ([heads] if unit == 'che' else [[h] for h in heads[:lod['faces']]])]
        blocks.append((body, faces))
        x = body['v']['x'].reshape(-1, 3) * 1e-4 * UNIT
        print(f"{unit} 第 {li} 級：身體 {len(body)}，臉 {[len(f) for f in faces]}，範圍 {x.min(0).round(2)} – {x.max(0).round(2)}", flush=True)
    if not old:
        head = b'WUZ5' + struct.pack('<fi', UNIT, len(joints)) + b''.join(struct.pack('<5f', *j) for j in joints)
        head += struct.pack('<i', len(crowns)) + b''.join(struct.pack('<4f', *c) for c in crowns)
    assert not old or (len(joints) == 1 and len(old) == len(blocks)), unit
    data = head + struct.pack('<i', len(blocks))
    for body, faces in blocks:
        data += struct.pack('<ii', len(faces), len(body)) + body.tobytes() + b''.join(struct.pack('<i', len(f)) + f.tobytes() for f in faces)
    open(path, 'wb').write(data)
    print(path, len(data), '關節', len(table or joints), flush=True)


def far_face(h, room, mean, joints, part, at):
    """最遠那級的臉只有幾十面。先剪再減會從鋸齒邊破開、露出裡面的頭髮，所以整顆頭先減，減完才丟掉被蓋住的三角形。"""
    t, m = h.whole
    beard = np.array([x.startswith('beard') and not x.endswith('_s') for x in h.mats])[m]
    got = []
    for some, n, out in ((np.array([x in SKIN for x in h.mats])[m], room * 2, 0), (beard, room // 3, .008)):      # 鬍鬚往外推一點，減面後才不會陷進臉裡
        if not some.any():
            continue
        v, tt, mm, c = reduce(h.v, t[some], m[some], h.c, n, .0002)
        a = v[tt]
        n = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])
        push = np.zeros_like(v)
        for k in range(3):
            np.add.at(push, tt[:, k], n)
        push /= np.maximum(np.linalg.norm(push, axis=1), 1e-12)[:, None]
        v = v + push * out
        if not out:      # 頭髮和冑也減得很粗，蓋不住底下的頭皮，所以蓋住的地方往內收
            under = np.array([not h.clear(Vector(q), Vector(d)) for q, d in zip(v, push)])
            v[under] -= push[under] * .012
        n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
        a, mid = v[tt], v[tt].mean(1)
        keep = np.array([any(h.clear(Vector(q), Vector(n[i])) for q in (mid[i], *(mid[i] * .4 + a[i] * .6))) for i in range(len(tt))])      # 三角形很大，只看中心會誤丟
        got.append(pack(v, tt[keep], mm[keep], c, h.mats, mean, part, at, joints, True, True))
    return np.concatenate(got)


def face(h, room, li, mean, joints, part, at):
    if li == 2:
        return far_face(h, room, mean, joints, part, at)
    hair = np.array([x.startswith('beard') and x.endswith('_s') for x in h.mats])[h.m]      # 鬍鬚的毛束有幾萬面，減了會變碎片；只留底下那層
    h.t, h.m = h.t[~hair], h.m[~hair]
    eye, beard = (np.array(x)[h.m] for x in ([x in EYES for x in h.mats], [x.startswith('beard') for x in h.mats]))
    got = []
    for some, share in ((eye, 8), (beard, 8)):      # 眼睛分開減，不然小小的眼珠會先消失；鬍鬚分開減，不然會和皮膚搶三角形
        if some.any():
            v, t, m, c = reduce(h.v, h.t[some], h.m[some], h.c, room // share, .0002)
            got.append(pack(v, t, m, c, h.mats, mean, part, at, joints, True, True))
    rest = ~eye & ~beard
    v, t, m, c = reduce(h.v, h.t[rest], h.m[rest], h.c, room - sum(len(g) for g in got), .0002)
    got.append(pack(v, t, m, c, h.mats, mean, part, at, joints, True, True))
    return np.concatenate(got)


ALL = ['ji', 'dao', 'dun', 'nu', 'ruishi', 'xijia', 'jiji', 'jinnu', 'qi', 'beidi', 'qishe', 'lead', 'guard', 'che', 'bearer', 'bearerqi', 'nublade', 'jinnublade']
if __name__ == '__main__':
    only = '--faces' in sys.argv
    src, dst, *want = [a for a in sys.argv[1:] if a != '--faces']
    for u in ALL if want == ['all'] else want:
        convert(u, src, dst, only)
