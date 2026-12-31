"""
戰國步卒共用核心: 骨架、幾何工具、材質、頭與手、姿勢與動作、程序化材質、貼圖烘焙與匯出。
各兵種的腳本 (build_wei_wuzu.py 魏武卒 / build_ji_bing.py 戟兵 ...) 以 from soldier_core import * 取用,
只負責堆出自己的衣甲和武器。所有兵種用同一副 36 根骨頭的骨架, 所以臉 (heads/) 和動作可以互換。

座標: Z 向上, 角色面向 -Y, 角色左手邊 = +X, 單位公尺。Rest pose = T-pose。
硬質部位 (甲、盔、武器) 以 bone parent 綁在骨頭上; 皮膚、布料、鞋靴用 Armature 蒙皮, 關節處連續彎曲。
"""
import bpy, bmesh, math, random, bisect, os, sys, json
from math import sin, cos, pi, radians
from mathutils import Vector, Matrix
import numpy as np

OUT_DIR = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, OUT_DIR)
from dims import *

random.seed(11)
I3 = Matrix.Identity(3)
I4 = Matrix.Identity(4)


def Rx(d, n=3): return Matrix.Rotation(radians(d), n, 'X')
def Ry(d, n=3): return Matrix.Rotation(radians(d), n, 'Y')
def Rz(d, n=3): return Matrix.Rotation(radians(d), n, 'Z')
def T(*v): return Matrix.Translation(Vector(v[0]) if len(v) == 1 else Vector(v))
def MX(s): return Matrix.Diagonal((s, 1, 1, 1))


def sstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def lerp_tab(tab, x):
    """tab: [(x, y...)], x 遞增或遞減皆可; 線性內插"""
    if tab[0][0] > tab[-1][0]:
        tab = tab[::-1]
    if x <= tab[0][0]:
        return tab[0][1:]
    for a, b in zip(tab, tab[1:]):
        if x <= b[0]:
            t = (x - a[0]) / (b[0] - a[0])
            return tuple(a[k] + (b[k] - a[k]) * t for k in range(1, len(a)))
    return tab[-1][1:]


def frame(origin, zdir, xhint=(1, 0, 0)):
    z = Vector(zdir).normalized()
    x = Vector(xhint)
    x = (x - x.project(z)).normalized()
    m = Matrix((x, z.cross(x), z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


# ----------------------------------------------------------------------------
# 骨架定義
# ----------------------------------------------------------------------------
G_L = Vector(GRIP)
G_R = Vector((-GRIP[0], GRIP[1], GRIP[2]))
HC = Vector(HEAD_C)
BONES = {}


def bone(name, head, tail, parent):
    BONES[name] = (Vector(head), Vector(tail), parent)


bone('root', (0, 0, 0), (0, 0.25, 0), None)
bone('hips', (0, 0, 0.93), (0, 0, 1.03), 'root')
bone('spine', (0, 0, 1.03), (0, 0, 1.20), 'hips')
bone('chest', (0, 0, 1.20), (0, 0, 1.43), 'spine')
bone('neck', (0, 0.012, 1.44), (0, 0.012, 1.50), 'chest')
bone('head', (0, 0.012, 1.50), (0, 0.012, 1.72), 'neck')
bone('plume', (0, 0.004, 1.775), (0, 0.11, 1.89), 'head')
bone('quiver', (-0.16, 0.21, 1.50), (0.09, 0.195, 1.03), 'chest')
bone('flap_front', (0, -0.13, 0.99), (0, -0.17, 0.64), 'hips')
bone('flap_back', (0, 0.13, 0.99), (0, 0.17, 0.64), 'hips')
bone('scabbard', (0.238, -0.13, 0.985), (0.238, 0.43, 0.60), 'hips')
bone('bag', (-0.17, 0.15, 1.00), (-0.19, 0.17, 0.82), 'hips')
for s, sfx in ((1, '.L'), (-1, '.R')):
    bone('shoulder' + sfx, (s * 0.03, 0, 1.42), (s * SH, 0, AZ), 'chest')
    bone('upper_arm' + sfx, (s * SH, 0, AZ), (s * EL, 0, AZ), 'shoulder' + sfx)
    bone('pauldron' + sfx, (s * (SH - 0.03), 0, AZ + 0.06), (s * (SH + 0.20), 0, AZ + 0.06), 'upper_arm' + sfx)
    bone('forearm' + sfx, (s * EL, 0, AZ), (s * WR, 0, AZ), 'upper_arm' + sfx)
    bone('hand' + sfx, (s * WR, 0, AZ), (s * (WR + 0.09), 0, AZ), 'forearm' + sfx)
    bone('fingers' + sfx, (s * (GRIP[0] + 0.020), 0, GRIP[2] + 0.037), (s * (GRIP[0] + 0.034), 0, GRIP[2] - 0.004), 'hand' + sfx)
    bone('thumb' + sfx, (s * (WR + 0.030), -0.034, AZ - 0.014), (s * (GRIP[0] - 0.029), -0.046, GRIP[2] + 0.017), 'hand' + sfx)
    bone('prop' + sfx, (s * GRIP[0], 0, GRIP[2]), (s * GRIP[0], -0.18, GRIP[2]), 'hand' + sfx)
    bone('thigh' + sfx, (s * HIPX, 0, HIPZ), (s * HIPX, -0.008, KNEEZ), 'hips')
    bone('tasset' + sfx, (s * 0.11, 0, 0.99), (s * 0.18, 0, 0.56), 'thigh' + sfx)
    bone('shin' + sfx, (s * HIPX, -0.008, KNEEZ), (s * HIPX, 0, ANKLEZ), 'thigh' + sfx)
    bone('foot' + sfx, (s * HIPX, 0, ANKLEZ), (s * HIPX, -0.17, 0.02), 'shin' + sfx)


# ----------------------------------------------------------------------------
# 姿勢工具: 每根骨頭的旋轉 D 以「T-pose 的世界軸」表示, 沿骨架鏈相乘
# ----------------------------------------------------------------------------
def fk(pose):
    out = {}
    for name, (h, t, par) in BONES.items():
        Lm = T(h) @ pose.get(name, I3).to_4x4() @ T(-h)
        if name + '_loc' in pose:
            Lm = T(pose[name + '_loc']) @ Lm
        out[name] = (out[par] @ Lm) if par else Lm
    return out


def parent_rot(pose, name):
    par = BONES[name][2]
    return fk(pose)[par].to_3x3() if par else I3.copy()


def frame3(a, b):
    a = Vector(a).normalized()
    b = Vector(b)
    b = (b - b.project(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()


def p_point(pose, name, rest_dir, world_dir):
    tgt = parent_rot(pose, name).inverted() @ Vector(world_dir).normalized()
    pose[name] = Vector(rest_dir).normalized().rotation_difference(tgt).to_matrix()


def p_orient(pose, name, ra, wa, rb, wb):
    pose[name] = parent_rot(pose, name).inverted() @ frame3(wa, wb) @ frame3(ra, rb).transposed()


def p_world(pose, name, Q):
    Rp = parent_rot(pose, name)
    pose[name] = Rp.inverted() @ Q @ Rp @ pose.get(name, I3)


PAULDRON_SPLAY = 0.0


def arm_pose(pose, s, upper_dir, fore_dir, grip_dir, roll=0.0):
    """用世界方向擺手臂: 上臂方向、前臂方向、武器前端方向"""
    sfx = '.L' if s > 0 else '.R'
    p_point(pose, 'upper_arm' + sfx, (s, 0, 0), upper_dir)
    u = Vector(upper_dir).normalized()
    if u.z > 0.15:                               # 手臂高舉時披膊不跟到底, 免得插進頭盔
        hv = Vector((u.x, u.y, 0.0))
        hv = hv.normalized() if hv.length > 0.3 else Vector((s, 0, 0))
        p_world(pose, 'pauldron' + sfx, u.rotation_difference(u.lerp(hv, 0.5).normalized()).to_matrix())
    elif u.z < -0.5 and PAULDRON_SPLAY:          # 手臂垂下時披膊略往外張 (搭在肩上而不是貼著手臂)
        p_world(pose, 'pauldron' + sfx, u.rotation_difference(u.lerp(Vector((s, 0, 0)), PAULDRON_SPLAY).normalized()).to_matrix())
    p_orient(pose, 'forearm' + sfx, (s, 0, 0), fore_dir, (0, -1, 0), grip_dir)
    p_point(pose, 'hand' + sfx, (0, -1, 0), grip_dir)
    if roll:
        p_world(pose, 'prop' + sfx, Matrix.Rotation(radians(roll), 3, Vector(grip_dir).normalized()))


def base_stance(spread=6.0, toe=10.0):
    p = {'hips_loc': Vector((0, 0, -(HIPZ - 0.06) * (1 - cos(radians(spread)))))}
    p['thigh.L'] = Ry(-spread); p['thigh.R'] = Ry(spread)
    p['foot.L'] = Ry(spread) @ Rz(toe); p['foot.R'] = Ry(-spread) @ Rz(-toe)
    return p


# ----------------------------------------------------------------------------
# 材質 (先建純色版; 存 .blend 前再升級成程序化節點)
# ----------------------------------------------------------------------------
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
MATS = {}
MAT_BASE = {}


def principled(m):
    try:
        m.use_nodes = True
    except Exception:
        pass
    b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if b is None:
        b = m.node_tree.nodes.new('ShaderNodeBsdfPrincipled')
        o = m.node_tree.nodes.new('ShaderNodeOutputMaterial')
        m.node_tree.links.new(b.outputs[0], o.inputs[0])
    return b


def mat(name, rgb, rough=0.6, metal=0.0, vcol=False):
    m = bpy.data.materials.new(name)
    b = principled(m)
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if vcol:
        b.inputs['Base Color'].default_value = (1, 1, 1, 1)
        vc = m.node_tree.nodes.new('ShaderNodeVertexColor')
        vc.layer_name = 'Col'
        m.node_tree.links.new(vc.outputs[0], b.inputs['Base Color'])
    m.diffuse_color = (*rgb, 1)
    m.roughness, m.metallic = rough, metal
    MATS[name] = m
    MAT_BASE[name] = (rgb, rough, metal)


mat('skin', (0.42, 0.25, 0.16), 0.48, vcol=True)
mat('lacq1', (0.070, 0.011, 0.010), 0.34)       # 髹漆皮甲片
mat('lacq2', (0.050, 0.010, 0.010), 0.38)
mat('lacq3', (0.092, 0.016, 0.012), 0.32)
mat('cord', (0.30, 0.16, 0.08), 0.8)        # 編甲的絲繩
mat('lacing', (0.045, 0.022, 0.018), 0.85)      # 甲片下的皮襯
mat('cloth', (0.235, 0.200, 0.150), 0.96)          # 麻布深衣
mat('trousers', (0.10, 0.095, 0.06), 0.92)
mat('leather', (0.10, 0.05, 0.025), 0.62)
mat('leather_dark', (0.04, 0.022, 0.013), 0.68)
mat('sash', (0.030, 0.036, 0.055), 0.9)
mat('helm', (0.20, 0.135, 0.05), 0.42, 1.0)        # 兜鍪: 青銅本色, 凹處帶綠鏽
mat('patina', (0.05, 0.10, 0.07), 0.6, 0.6)    # 青銅綠鏽
mat('bronze', (0.24, 0.15, 0.05), 0.40, 1.0)
mat('blade', (0.20, 0.15, 0.08), 0.26, 1.0)
mat('wood', (0.11, 0.055, 0.025), 0.55)
mat('wood_dark', (0.07, 0.035, 0.02), 0.5)
mat('scabbard', (0.07, 0.012, 0.012), 0.36)
mat('hair', (0.012, 0.010, 0.008), 0.55)
for _n, _c in (('beard', (0.014, 0.011, 0.009)), ('beard_grey', (0.150, 0.140, 0.130))):      # 鬍鬚: 底層; _s = 毛束
    mat(_n, _c, 0.55)
    mat(_n + '_s', _c, 0.50)
mat('plume', (0.10, 0.07, 0.035), 0.6)
mat('eye_white', (0.62, 0.58, 0.54), 0.14)
mat('iris', (0.045, 0.02, 0.009), 0.08)
mat('pupil', (0.004, 0.004, 0.004), 0.05)
mat('fletch', (0.45, 0.43, 0.37), 0.9)
mat('string', (0.50, 0.44, 0.30), 0.85)
mat('trim', (0.10, 0.02, 0.015), 0.9)            # 菱紋織錦滾邊
mat('trimcloth', (0.085, 0.018, 0.014), 0.9)     # 交領的深絳色緣
mat('linen', (0.40, 0.36, 0.27), 0.94)           # 中衣 (內襯領)
mat('sack', (0.25, 0.21, 0.14), 0.95)
LACQ = ['lacq1', 'lacq1', 'lacq1', 'lacq2', 'lacq3']


# ----------------------------------------------------------------------------
# 幾何工具
# ----------------------------------------------------------------------------
SOFT_PIECE = 0.13               # 半硬零件裡, 比這個小的獨立零件 (甲片、釘、繩) 整個一起動


class Part:
    """一個獨立物件。bone 給定 -> 硬綁在該骨頭; wfn 給定 -> 蒙皮 (位置 -> {骨頭: 權重})
    soft: 給了 bone 之後再設 P.soft = 權重函式 -> 「半硬」: 網格座標和硬綁時完全一樣 (UV 與烘好的貼圖不變), 但改用蒙皮;
          小零件 (甲片、釘、繩) 整個用自己中心的權重, 所以是整片一起動、本身不變形, 大片的 (襯底、皮帶) 才逐點取權重。"""

    def __init__(self, name, bone, group, wfn):
        self.name, self.bone, self.group, self.wfn = name, bone, group, wfn
        self.soft = None
        self.bm = bmesh.new()
        self.mats, self.groups = [], []
        self.dl = self.bm.verts.layers.deform.verify()
        self.cl = self.bm.verts.layers.float_color.new('Col')
        self.pl = self.bm.verts.layers.float_vector.new('pat')
        self.fl = self.bm.verts.layers.float_vector.new('fuv')          # 臉部貼圖的座標 (u, v) 和遮罩

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def gi(self, g):
        if g not in self.groups:
            self.groups.append(g)
        return self.groups.index(g)


PARTS = {}


def part(name, bone=None, group='Body', wfn=None):
    if name not in PARTS:
        PARTS[name] = Part(name, bone, group, wfn)
    return PARTS[name]


def sgnpow(v, e):
    return math.copysign(abs(v) ** e, v)


def se(theta, rx, ry, n=2.0):
    e = 2.0 / n
    return sgnpow(cos(theta), e) * rx, sgnpow(sin(theta), e) * ry


_arc_cache = {}


def se_arc(frac, rx, ry, n):
    """依弧長比例 (0..1, 0 = +X, 0.25 = +Y) 取超橢圓上的點"""
    key = (round(rx, 4), round(ry, 4), n)
    tab = _arc_cache.get(key)
    if tab is None:
        N = 360
        pts = [se(2 * pi * i / N, rx, ry, n) for i in range(N + 1)]
        cum = [0.0]
        for a, b in zip(pts, pts[1:]):
            cum.append(cum[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
        tab = (pts, cum)
        _arc_cache[key] = tab
    pts, cum = tab
    target = (frac % 1.0) * cum[-1]
    i = min(bisect.bisect_right(cum, target) - 1, len(pts) - 2)
    seg = cum[i + 1] - cum[i]
    t = (target - cum[i]) / seg if seg > 0 else 0.0
    return (pts[i][0] + (pts[i + 1][0] - pts[i][0]) * t, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t)


def _finish(p, faces, mat_name, smooth):
    mi = p.mi(mat_name)
    for f in faces:
        f.material_index = mi
        f.smooth = smooth
    return faces


def loft(p, rings, mat_name, seg=24, M=None, caps=(True, True), n=2.0, smooth=True, a0=0.0, a1=2 * pi):
    """rings: [(cx, cy, cz, rx, ry)], 截面在 local XY, 沿 local Z 堆疊"""
    bm = p.bm
    M = I4 if M is None else M
    full = abs((a1 - a0) - 2 * pi) < 1e-6
    cnt = seg if full else seg + 1
    loops = []
    for (cx, cy, cz, rx, ry) in rings:
        loop = []
        for i in range(cnt):
            x, y = se(a0 + (a1 - a0) * i / seg, rx, ry, n)
            loop.append(bm.verts.new(M @ Vector((cx + x, cy + y, cz))))
        loops.append(loop)
    faces = []
    for a, b in zip(loops, loops[1:]):
        for i in range(seg):
            j = (i + 1) % cnt
            faces.append(bm.faces.new((a[i], a[j], b[j], b[i])))
    if full:
        if caps[0]:
            faces.append(bm.faces.new(loops[0][::-1]))
        if caps[1]:
            faces.append(bm.faces.new(loops[-1]))
    return _finish(p, faces, mat_name, smooth)


def band(p, c, z0, z1, rx, ry, mat_name, M=None, seg=24, n=2.0):
    return loft(p, [(c[0], c[1], z0, rx, ry), (c[0], c[1], z1, rx, ry)], mat_name, seg=seg, M=M, n=n, smooth=False)


def sphere(p, c, r, mat_name, seg=12, rings=7, scale=(1, 1, 1), M=None):
    rr = []
    for k in range(rings + 1):
        phi = 0.15 + (pi - 0.30) * k / rings
        rr.append((c[0], c[1], c[2] - r * scale[2] * cos(phi), r * scale[0] * sin(phi), r * scale[1] * sin(phi)))
    return loft(p, rr, mat_name, seg=seg, M=M)


def box(p, c, size, mat_name, M=None, taper=1.0, smooth=False):
    bm = p.bm
    M = I4 if M is None else M
    c = Vector(c)
    sx, sy, sz = size[0] / 2, size[1] / 2, size[2] / 2
    vs = []
    for z, k in ((-sz, 1.0), (sz, taper)):
        for x, y in ((-sx, -sy), (sx, -sy), (sx, sy), (-sx, sy)):
            vs.append(bm.verts.new(M @ (c + Vector((x * k, y * k, z)))))
    idx = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    return _finish(p, [bm.faces.new([vs[i] for i in f]) for f in idx], mat_name, smooth)


def tube(p, pts, radii, mat_name, seg=8, caps=True, up=(0, 0, 1), smooth=True, closed=False,
         normals=None, phase=0.0, M=None):
    """沿路徑的管; radii 可為單值或每點 (rn, rb)"""
    bm = p.bm
    M = I4 if M is None else M
    pts = [M @ Vector(q) for q in pts]
    n = len(pts)
    if isinstance(radii, (int, float)):
        radii = [radii] * n
    up = M.to_3x3() @ Vector(up)
    loops, nrm = [], None
    for i in range(n):
        if closed:
            t = (pts[(i + 1) % n] - pts[(i - 1) % n]).normalized()
        else:
            t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        if normals is not None:
            nrm = M.to_3x3() @ Vector(normals[i])
        elif nrm is None:
            nrm = up.copy()
            if (nrm - nrm.project(t)).length < 1e-4:
                nrm = Vector((1, 0, 0))
        nrm = (nrm - nrm.project(t)).normalized()
        b = t.cross(nrm)
        r = radii[i]
        rn, rb = r if isinstance(r, (tuple, list)) else (r, r)
        loops.append([bm.verts.new(pts[i] + nrm * cos(phase + 2 * pi * k / seg) * rn
                                   + b * sin(phase + 2 * pi * k / seg) * rb) for k in range(seg)])
    faces = []
    pairs = list(zip(loops, loops[1:])) + ([(loops[-1], loops[0])] if closed else [])
    for a, b in pairs:
        for i in range(seg):
            j = (i + 1) % seg
            faces.append(bm.faces.new((a[i], a[j], b[j], b[i])))
    if caps and not closed:
        faces.append(bm.faces.new(loops[0][::-1]))
        faces.append(bm.faces.new(loops[-1]))
    return _finish(p, faces, mat_name, smooth)


def ribbon(p, pts, normals, width, thick, mat_name, closed=False, M=None):
    r = (thick / 2 * math.sqrt(2), width / 2 * math.sqrt(2))
    return tube(p, pts, [r] * len(pts), mat_name, seg=4, normals=normals, phase=pi / 4, smooth=False, closed=closed, M=M)


def sheet(p, S, nu, nv, mat_name, closed_u=False, thick=0.0, smooth=True, band=None, pat=None):
    """參數曲面 S(u, v) (u, v 皆 0..1) -> 四邊形網格; thick != 0 時沿法線加厚成有厚度的布/皮。
    band = (v0, v1, 材質): 這段 v 範圍改用另一種材質 (滾邊); pat(u, v) -> 滾邊花紋用的座標"""
    bm = p.bm
    cols = nu if closed_u else nu + 1

    def grid(off):
        g = []
        for j in range(nv + 1):
            row = []
            for i in range(cols):
                u, v = i / nu, j / nv
                q = S(u, v)
                if off:
                    e = 2e-3
                    q = q + (S(u + e, v) - S(u - e, v)).cross(S(u, v + e) - S(u, v - e)).normalized() * off
                bv = bm.verts.new(q)
                if pat:
                    bv[p.pl] = (*pat(u, v), 0.0)
                row.append(bv)
            g.append(row)
        return g

    def quads(g):
        fs = [bm.faces.new((g[j][i], g[j][(i + 1) % cols], g[j + 1][(i + 1) % cols], g[j + 1][i]))
              for j in range(nv) for i in range(nu)]
        _finish(p, fs, mat_name, smooth)
        if band:
            mi = p.mi(band[2])
            for k, f in enumerate(fs):
                if band[0] <= (k // nu + 0.5) / nv <= band[1]:
                    f.material_index = mi
        return fs

    g0 = grid(0)
    faces = quads(g0)
    if thick:
        g1 = grid(thick)
        faces += quads(g1)
        rim = []
        for j in (0, nv):
            for i in range(nu):
                i2 = (i + 1) % cols
                rim.append(bm.faces.new((g0[j][i], g0[j][i2], g1[j][i2], g1[j][i])))
        if not closed_u:
            for i in (0, nu):
                for j in range(nv):
                    rim.append(bm.faces.new((g0[j][i], g0[j + 1][i], g1[j + 1][i], g1[j][i])))
        _finish(p, rim, band[2] if band and band[1] >= 1.0 else mat_name, smooth)
        faces += rim
    return faces


def stitch_line(p, pts, nrms, lift=0.0032, side=0.0, step=0.0085, ln=0.0048, hw=0.0011, mat_name='string'):
    """沿路徑排一列縫線 (每一針是一小段凸起)"""
    bm = p.bm
    pts = [Vector(q) for q in pts]
    cum = [0.0]
    for a, b in zip(pts, pts[1:]):
        cum.append(cum[-1] + (b - a).length)
    d = step / 2
    while d < cum[-1] - ln / 2:
        i = min(bisect.bisect_right(cum, d) - 1, len(pts) - 2)
        t = (d - cum[i]) / max(cum[i + 1] - cum[i], 1e-9)
        n = Vector(nrms[i]).lerp(Vector(nrms[i + 1]), t).normalized()
        tg = (pts[i + 1] - pts[i]).normalized()
        sd = tg.cross(n).normalized()
        c = pts[i].lerp(pts[i + 1], t) + n * lift + sd * side
        q = [bm.verts.new(c + tg * (a * ln / 2) + sd * (b * hw)) for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
        r0 = bm.verts.new(c - tg * (ln * 0.3) + n * (hw * 1.1))
        r1 = bm.verts.new(c + tg * (ln * 0.3) + n * (hw * 1.1))
        _finish(p, [bm.faces.new((q[0], q[1], r0)), bm.faces.new((q[1], q[2], r1, r0)),
                    bm.faces.new((q[2], q[3], r1)), bm.faces.new((q[3], q[0], r0, r1))], mat_name, True)
        d += step


def bound_strap(p, pts, nrms, width, thick, mat_name='leather_dark', closed=False, stitch=True):
    """皮革包邊/皮帶 + 兩側縫線"""
    ribbon(p, pts, nrms, width, thick, mat_name, closed=closed)
    if stitch:
        loop = list(pts) + ([pts[0]] if closed else [])
        nl = list(nrms) + ([nrms[0]] if closed else [])
        for sd in ((-1, 1) if width > 0.02 else (0,)):
            stitch_line(p, loop, nl, lift=thick / 2 + 0.0002, side=sd * (width / 2 - 0.0035))


def folds(theta, z, k, seed=0.0):
    """布料的縱向皺褶 (-1..1)"""
    return (0.55 * sin(k * theta + 2.5 * sin(z * 9 + seed) + seed)
            + 0.30 * sin((2 * k + 1) * theta + seed * 2.1 + z * 14)
            + 0.15 * sin((4 * k + 1) * theta + seed * 3.7 - z * 23))


def prof_surface(profile, n, off=0.0, M=None):
    """profile: [(z, rx, ry, cy)] 由上到下; 回傳 S(u, v): u=弧長比例, v=profile 浮點索引"""
    def S(u, v):
        v = max(0.0, min(len(profile) - 1.0, v))
        i = min(int(v), len(profile) - 2)
        t = v - i
        z, rx, ry, cy = [profile[i][k] + (profile[i + 1][k] - profile[i][k]) * t for k in range(4)]
        x, y = se_arc(u, rx + off, ry + off, n)
        q = Vector((x, cy + y, z))
        return q if M is None else M @ q
    return S


OUTLINE = [(-1, -0.72), (-0.78, -1), (0.78, -1), (1, -0.72), (1, 0.80), (0.84, 1), (-0.84, 1), (-1, 0.80)]


def lamellar(p, S, u0, u1, nu, v0, v1, nv, inside, th=0.0034, wf=0.585, hf=0.62, cords=True, mats=LACQ,
             deco=None, stud_mat='bronze', stud_r=0.0040, lace_mat='cord', cord_mat='cord', cord_w=0.0026):
    """在曲面 S(u,v) 上鋪甲片: 削角矩形、左右與上下互相壓疊、每片兩道編繩。v 增加的方向為「下」。"""
    bm = p.bm
    du, dv = (u1 - u0) / nu, (v1 - v0) / nv
    for j in range(nv):
        v = v0 + (j + 0.5) * dv
        for i in range(nu):
            u = u0 + (i + 0.5) * du
            c = S(u, v)
            tu = S(u + du * 0.5, v) - S(u - du * 0.5, v)
            tv = S(u, v + dv * 0.5) - S(u, v - dv * 0.5)
            eu, ev = tu.normalized(), tv.normalized()
            nrm = eu.cross(ev).normalized()
            if nrm.dot(c - inside(c)) < 0:
                nrm = -nrm
            rot = random.uniform(-0.035, 0.035)
            eu, ev = (eu + ev * rot).normalized(), (ev - eu * rot).normalized()
            w, h = tu.length * wf, tv.length * hf
            jit = random.uniform(0, 0.0008)

            def lift(a, b):
                return 0.0012 + jit + th * 0.55 * (a * 0.5 + 0.5) + th * 0.95 * (b * 0.5 + 0.5)

            base = [bm.verts.new(c + eu * (a * w) + ev * (b * h) + nrm * lift(a, b)) for a, b in OUTLINE]
            top = [bm.verts.new(c + eu * (a * w * 0.93) + ev * (b * h * 0.95) + nrm * (lift(a, b) + th)) for a, b in OUTLINE]
            ctr = bm.verts.new(c + nrm * (lift(0, 0) + th + 0.0016))                     # 中央微凸
            faces = [bm.faces.new((top[k], top[(k + 1) % 8], ctr)) for k in range(8)]
            faces += [bm.faces.new((base[k], base[(k + 1) % 8], top[(k + 1) % 8], top[k])) for k in range(8)]
            _finish(p, faces, random.choice(mats), True)
            for k in range(8):
                bm.edges.get((top[k], top[(k + 1) % 8])).smooth = False
                bm.edges.get((base[k], top[k])).smooth = False
            if cords:                                                                    # 露在外面的編繩 (上二下二)
                for a, b, hl in ((-0.40, -0.38, 0.17), (0.40, -0.38, 0.17), (-0.40, 0.60, 0.22), (0.40, 0.60, 0.22)):
                    cc = c + eu * (a * w) + ev * (b * h)
                    e0, e1 = cc - ev * (hl * h), cc + ev * (hl * h)
                    z0, z1 = lift(a, b - hl) + th + 0.0004, lift(a, b + hl) + th + 0.0004
                    hw = cord_w
                    q = [bm.verts.new(e0 - eu * hw + nrm * z0), bm.verts.new(e0 + eu * hw + nrm * z0),
                         bm.verts.new(e1 + eu * hw + nrm * z1), bm.verts.new(e1 - eu * hw + nrm * z1)]
                    r0 = bm.verts.new(e0 + ev * (0.1 * hl * h) + nrm * (z0 + 0.0019))
                    r1 = bm.verts.new(e1 - ev * (0.1 * hl * h) + nrm * (z1 + 0.0019))
                    fs = [bm.faces.new((q[0], q[1], r0)), bm.faces.new((q[1], q[2], r1, r0)),
                          bm.faces.new((q[2], q[3], r1)), bm.faces.new((q[3], q[0], r0, r1))]
                    _finish(p, fs, cord_mat, True)
            if deco == 'rivets':                                                         # 皮甲片四角的鉚釘
                for a, b in ((-0.45, -0.33), (0.70, -0.33), (-0.45, 0.70), (0.70, 0.70)):
                    stud(p, c + eu * (a * w) + ev * (b * h) + nrm * (lift(a, b) + th - 0.0004), nrm, eu, stud_r, stud_mat)
            elif deco == 'lace':                                                         # 甲裙片上緣的橫向縫綴
                for a in (-0.34, 0.40):
                    cc = c + eu * (a * w) + ev * (-0.30 * h)
                    hl, hw = 0.23 * w, 0.0030
                    e0, e1 = cc - eu * hl, cc + eu * hl
                    z0, z1 = lift(a - 0.2, -0.3) + th + 0.0004, lift(a + 0.2, -0.3) + th + 0.0004
                    q = [bm.verts.new(e0 - ev * hw + nrm * z0), bm.verts.new(e0 + ev * hw + nrm * z0),
                         bm.verts.new(e1 + ev * hw + nrm * z1), bm.verts.new(e1 - ev * hw + nrm * z1)]
                    r0 = bm.verts.new(e0 + eu * (0.2 * hl) + nrm * (z0 + 0.0017))
                    r1 = bm.verts.new(e1 - eu * (0.2 * hl) + nrm * (z1 + 0.0017))
                    _finish(p, [bm.faces.new((q[0], q[1], r0)), bm.faces.new((q[1], q[2], r1, r0)),
                                bm.faces.new((q[2], q[3], r1)), bm.faces.new((q[3], q[0], r0, r1))], lace_mat, True)


def rivets(p, pts, r, mat_name, M=None):
    for q in pts:
        sphere(p, q, r, mat_name, seg=8, rings=4, M=M)


def stud(p, c, n, t, r, mat_name, seg=6):
    """低面數的鉚釘頭: c = 底面中心, n = 法線, t = 切線"""
    bm = p.bm
    n, t = Vector(n).normalized(), Vector(t).normalized()
    b = n.cross(t).normalized()
    r0 = [bm.verts.new(c + (t * cos(2 * pi * k / seg) + b * sin(2 * pi * k / seg)) * r) for k in range(seg)]
    r1 = [bm.verts.new(c + (t * cos(2 * pi * k / seg) + b * sin(2 * pi * k / seg)) * (r * 0.66) + n * (r * 0.55)) for k in range(seg)]
    top = bm.verts.new(c + n * (r * 0.82))
    fs = [bm.faces.new((r0[k], r0[(k + 1) % seg], r1[(k + 1) % seg], r1[k])) for k in range(seg)]
    fs += [bm.faces.new((r1[k], r1[(k + 1) % seg], top)) for k in range(seg)]
    _finish(p, fs, mat_name, True)


def add_mesh(p, d, mat_name, mats=None, fmask=None, mirror=False, weights=None, col=True, fuv=None, tint=(0.84, 0.76, 0.70)):
    """把 npz 網格 (v, f, 可選 col/mat) 加進部件。mirror: 鏡射到右側。weights: {骨頭: 每頂點權重}"""
    bm = p.bm
    V, Fc = d['v'], d['f']
    C = d['col'] if (col and 'col' in d) else None
    fm = d['mat'] if (mats and 'mat' in d) else None
    vmap = {}
    faces_by_mat = {}
    for fi in range(len(Fc)):
        if fmask is not None and not fmask[fi]:
            continue
        vs = []
        for vi in Fc[fi]:
            vi = int(vi)
            bv = vmap.get(vi)
            if bv is None:
                x, y, z = V[vi]
                bv = bm.verts.new((-x if mirror else x, y, z))
                if C is not None:
                    bv[p.cl] = (C[vi][0] * tint[0], C[vi][1] * tint[1], C[vi][2] * tint[2], 1.0)
                if fuv is not None:
                    bv[p.fl] = fuv[vi]
                if weights:
                    for g, w in weights.items():
                        if w[vi] > 1e-4:
                            bv[p.dl][p.gi(g)] = float(w[vi])
                vmap[vi] = bv
            vs.append(bv)
        if mirror:
            vs = vs[::-1]
        try:
            f = bm.faces.new(vs)
        except ValueError:
            continue
        faces_by_mat.setdefault(mats[int(fm[fi])] if fm is not None else mat_name, []).append(f)
    for m, fs in faces_by_mat.items():
        _finish(p, fs, m, True)


def load(name):
    return np.load(os.path.join(OUT_DIR, 'organic', name + '.npz'))


# ----------------------------------------------------------------------------
# 蒙皮權重函式 (依 rest 位置)
# ----------------------------------------------------------------------------
def arm_w(sfx):
    def w(co):
        x = abs(co.x)
        ts = sstep(SH - 0.04, SH + 0.04, x)
        te = sstep(EL - 0.035, EL + 0.035, x)
        tw = sstep(WR - 0.012, WR + 0.020, x)
        return {'shoulder' + sfx: 1 - ts, 'upper_arm' + sfx: ts * (1 - te), 'forearm' + sfx: te * (1 - tw), 'hand' + sfx: tw}
    return w


def leg_w(sfx):
    def w(co):
        th = sstep(HIPZ - 0.03, HIPZ + 0.05, co.z)
        tk = sstep(KNEEZ - 0.05, KNEEZ + 0.05, co.z)
        ta = sstep(ANKLEZ - 0.02, ANKLEZ + 0.04, co.z)
        return {'hips': th, 'thigh' + sfx: (1 - th) * tk, 'shin' + sfx: (1 - tk) * ta, 'foot' + sfx: 1 - ta}
    return w


def head_w(co):
    s = co.z + 1.2 * max(0.0, -co.y - 0.02)
    th = sstep(1.490, 1.535, s)
    tc = 1 - sstep(1.445, 1.490, s)
    return {'head': th, 'chest': (1 - th) * tc, 'neck': (1 - th) * (1 - tc)}


# ----------------------------------------------------------------------------
# 軀幹 (三屬之甲: 上身甲)
# ----------------------------------------------------------------------------
NT = 2.4
TORSO = [(1.468, 0.072, 0.072, 0.014), (1.455, 0.105, 0.086, 0.012), (1.440, 0.150, 0.102, 0.008), (1.420, 0.178, 0.114, 0.004),
         (1.355, 0.190, 0.133, -0.004), (1.285, 0.188, 0.139, -0.007), (1.215, 0.181, 0.137, -0.007), (1.145, 0.174, 0.133, -0.004),
         (1.075, 0.170, 0.130, -0.001), (1.005, 0.172, 0.130, 0.0), (0.960, 0.174, 0.132, 0.0)]
S_TORSO = prof_surface(TORSO, NT)
CUIRASS_TOP = 4          # TORSO 的第 4 圈 (z = 1.355) 以下才有甲片; 以上是深衣的肩與交領


def torso_at(u, z, off=0.0):
    for i in range(len(TORSO) - 1):
        if TORSO[i][0] >= z >= TORSO[i + 1][0]:
            t = (TORSO[i][0] - z) / (TORSO[i][0] - TORSO[i + 1][0])
            return prof_surface(TORSO, NT, off)(u, i + t)
    return prof_surface(TORSO, NT, off)(u, len(TORSO) - 1)


def axis_z(c):
    return Vector((0, 0, c.z))


def torso_w(co):
    """身甲的權重: 胸甲、腹甲不再各自硬綁一根骨頭, 而是依高度在 hips / spine / chest 之間漸變。
    腰一彎一扭, 每一排甲片各動一點、彼此滑動, 兩段之間就不會張開一道縫。"""
    h = sstep(1.085, 1.000, co.z)
    c = sstep(1.12, 1.31, co.z)
    return {'hips': h, 'spine': 1 - h - c, 'chest': c}


def rings_of(profile, i0, i1, shrink=0.0):
    return [(0, cy, z, rx - shrink, ry - shrink) for (z, rx, ry, cy) in profile[i0:i1 + 1]]


def torso_ang(a, z, off=0.0):
    """身體表面上、角度 a (弧度, 0 = +X, -90 度 = 正面)、高度 z 的點"""
    rx, ry, cy = lerp_tab(TORSO, z)
    x, y = se(a, rx + off, ry + off, NT)
    return Vector((x, cy + y, z))


def torso_nrm(a, z):
    e = 1e-3
    n = (torso_ang(a + e, z) - torso_ang(a - e, z)).cross(torso_ang(a, z + e) - torso_ang(a, z - e))
    return n.normalized() if n.length > 1e-12 else Vector((cos(a), sin(a), 0))



def strap_pt(x0, z, front, off=0.0):
    rx, ry, cy = lerp_tab(TORSO, z)
    k = min(0.999, abs(x0) / (rx + off))
    y = (ry + off) * (1 - k ** NT) ** (1 / NT)
    return Vector((x0, cy + (-y if front else y), z))




def front_nrm(x, z, off):
    e = 1e-3
    n = (strap_pt(x + e, z, True, off) - strap_pt(x - e, z, True, off)).cross(strap_pt(x, z + e, True, off) - strap_pt(x, z - e, True, off))
    n.normalize()
    return -n if n.y > 0 else n


def shoulder_cloth(P, mat_name='cloth'):
    """衣袍的肩與上胸 (胸甲上緣以上)"""
    def S_shoulder(u, v):
        q = S_TORSO(u, v * 4.5)
        k = 1 + (0.012 * folds(2 * pi * u, q.z * 3, 7, 0.4) + 0.006 * folds(2 * pi * u, q.z * 5, 17, 2.1)) * sstep(0.05, 0.55, v)
        return Vector((q.x * k, q.y * k, q.z))
    sheet(P, S_shoulder, 144, 20, mat_name, closed_u=True)


def collar(P, inner='linen', outer='cloth', slim=1.0):
    for s, off, mt, dz, rb, xe in ((-1, 0.0015, inner, 0.011, 0.016, 0.016), (1, 0.0045, inner, 0.011, 0.016, 0.016),
                                   (-1, 0.0050, outer, 0.0, 0.0215, 0.056), (1, 0.0115, outer, 0.0, 0.0215, 0.056)):
        pts, nrms, rad = [], [], []
        a1 = radians(-42)                                                # 頸後 (90 度) 繞到側前方, 寬領貼著頸子立起來
        for k in range(17):
            t = k / 16
            a = radians(90) + (a1 - radians(90)) * t
            z = 1.512 + dz - 0.016 * t
            aa = a if s > 0 else pi - a
            q = torso_ang(aa, z, off - 0.011 + 0.004 * t)
            nr = (torso_nrm(aa, z) + Vector((0, 0, 0.45 - 0.25 * t))).normalized()       # 領子上緣略往外翻
            pts.append(q)
            nrms.append(nr)
        x1, z1 = pts[-1].x, pts[-1].z
        for k in range(1, 25):                                           # 斜向胸口, 越過中線收進胸甲上緣
            t = k / 24
            x = x1 + (-s * xe - x1) * t
            z = z1 + (1.340 + dz * 2.2 - z1) * t ** 0.9
            o2 = off * (1 - 0.6 * sstep(0.8, 1.0, t))
            pts.append(strap_pt(x, z, True, o2))
            nrms.append(front_nrm(x, z, o2))
        for k in range(len(pts)):
            t = k / (len(pts) - 1)
            rad.append((0.0048 * (1 + 0.15 * sin(t * 41 + s)), rb * slim * (1 + 0.07 * sin(t * 31 + s) + 0.04 * sin(t * 57 + 2.0 * s))))
        tube(P, pts, rad, mt, seg=14, normals=nrms)
    q0 = strap_pt(0.004, 1.392, True, 0.017)                                                 # 領口的繫帶
    for dx, ln in ((-0.008, 0.046), (0.006, 0.034)):
        tube(P, [q0 + Vector((dx * t, -0.003 * sin(t * pi) - 0.008 * t, -ln * t)) for t in (0, 0.3, 0.65, 1.0)], 0.0022, inner, seg=6)
    sphere(P, q0, 0.0050, inner, seg=8, rings=5)


def shoulder_straps(P, mat_name='leather', studs=False):
    for s in (1, -1):                                                  # 肩帶: 前後身甲以皮帶和銅扣相連
        x0 = s * 0.108
        zs = [1.322, 1.36, 1.40, 1.43, 1.447]
        pts = [strap_pt(x0, z, True, 0.019 if z < 1.37 else 0.006) for z in zs] + [Vector((x0, 0.011, 1.460))] \
            + [strap_pt(x0, z, False, 0.019 if z < 1.37 else 0.006) for z in reversed(zs)]
        nrms = [(q - Vector((x0 * 0.4, 0.008, 1.36))).normalized() for q in pts]
        bound_strap(P, pts, nrms, 0.028, 0.005, mat_name)
        q, n = pts[2].lerp(pts[1], 0.4), nrms[2]
        box(P, (0, 0, 0), (0.038, 0.030, 0.008), 'bronze', M=frame(q + n * 0.005, n))
        box(P, (0, 0, 0), (0.022, 0.014, 0.010), 'leather_dark', M=frame(q + n * 0.005, n))
        if studs:
            for j in (0, 3, 9, 6):
                stud(P, pts[j] + nrms[j] * 0.0024, nrms[j], Vector((1, 0, 0)), 0.0042, 'bronze')


# ----------------------------------------------------------------------------
# 頭 (三張臉, 每張是獨立部件) 與手
# ----------------------------------------------------------------------------
FACE_TEX = {}
FACE_TAGS = tuple('ABCDEFGH')
GREY_BEARD = ('E',)                    # 花白鬍鬚的臉
with open(os.path.join(OUT_DIR, 'faces.json')) as _f:
    UNIT_FACES = json.load(_f)         # 各兵種配哪三張臉; 第一張是主檔裡預設的那張
ER = EYE_R * HEAD_S


def build_heads():
    for tag in FACE_TAGS:
        P = part('Head_' + tag, group='Heads', wfn=head_w)
        hd = load('head_' + tag.lower())
        mat('skin_' + tag, (0.42, 0.25, 0.16), 0.48, vcol=True)                           # 每張臉自己的皮膚材質 (帶人像貼圖)
        FACE_TEX[tag] = os.path.join(OUT_DIR, 'organic', str(hd['tex']))
        add_mesh(P, hd, 'skin_' + tag, fuv=[tuple(float(c) for c in r) for r in hd['fuv']])
        if os.path.exists(os.path.join(OUT_DIR, 'organic', f'hair_{tag.lower()}.npz')):
            hr = load('hair_' + tag.lower())
            bn = 'beard_grey' if tag in GREY_BEARD else 'beard'
            add_mesh(P, hr, bn)
            add_mesh(P, {'v': hr['sv'], 'f': hr['sf']}, bn + '_s', fuv=[(float(a), float(b), 0.0) for a, b in hr['suv']])
        ex, ey, ez = (float(c) for c in hd['eye'])                                       # 每張臉的眼距不同
        for s in (1, -1):
            ME = T(HC + Vector((s * ex, ey, ez)) * HEAD_S) @ Rx(90, 4)                 # local z = 視線方向 (-Y)

            def ring(deg, k=1.0):
                return (0, 0, ER * k * cos(radians(deg)), ER * k * sin(radians(deg)), ER * k * sin(radians(deg)))
            loft(P, [ring(175), ring(150), ring(120), ring(90), ring(65), ring(45), ring(31)], 'eye_white', seg=20, M=ME, caps=(True, False))
            loft(P, [ring(31), ring(28, 1.004), ring(20, 1.008), ring(10, 1.010)], 'iris', seg=20, M=ME, caps=(False, False))
            loft(P, [ring(10, 1.010), ring(5, 1.011), ring(1, 1.011)], 'pupil', seg=20, M=ME, caps=(False, True))


def HL(x, y, z):                       # 頭部區域座標 -> 世界
    return HC + Vector((x, y, z)) * HEAD_S


SKIRT = [(1.000, 0.176, 0.134, 0.0), (0.800, 0.200, 0.160, -0.004), (0.520, 0.222, 0.185, -0.008)]


def hem_surface(a0, a1, z0, z1, seed, shrink=0.012):
    """深衣下襬: 沿甲裙內側垂下的麻布, 帶縱向皺褶與不齊的下緣"""
    def S(u, v):
        th = a0 + (a1 - a0) * u
        z = z0 + (z1 - z0) * v
        rx, ry, cy = lerp_tab(SKIRT, z) if z >= 0.52 else lerp_tab([(0.52, 0.222, 0.185, -0.008), (0.40, 0.232, 0.196, -0.010)], z)
        k = 1 + (0.025 + 0.075 * v) * folds(th, z, 9, seed) + 0.012 * v * sin(th * 31 + seed)
        x, y = se(th, (rx - shrink) * k, (ry - shrink) * k, NT)
        return Vector((x, cy + y, z - 0.012 * v * (0.5 + 0.5 * sin(th * 7 + seed))))
    return S


def hem_pat(a0, a1, vb):
    return lambda u, v: ((a0 + (a1 - a0) * u) * 0.21, (v - vb) / (1 - vb))


ARM, HAND = load('arm'), load('hand')
_ac = ARM['v'][ARM['f']].mean(axis=1)
_hf = HAND['f']
_hw = (HAND['w_fingers'][_hf].mean(axis=1), HAND['w_thumb'][_hf].mean(axis=1))


def build_hands(s):
    """手掌 / 四指 / 拇指 (三個獨立部件)"""
    sfx = '.L' if s > 0 else '.R'
    mir = s < 0
    aw = arm_w(sfx)
    hw = {'fingers' + sfx: HAND['w_fingers'], 'thumb' + sfx: HAND['w_thumb']}
    hx = HAND['v'][:, 0]
    tw = np.clip((hx - (WR - 0.012)) / 0.032, 0, 1)
    tw = tw * tw * (3 - 2 * tw)
    rest = 1 - HAND['w_fingers'] - HAND['w_thumb']
    hw['hand' + sfx] = rest * tw
    hw['forearm' + sfx] = rest * (1 - tw)
    add_mesh(part('Hand' + sfx, wfn=aw), HAND, 'skin', fmask=(_hw[0] < 0.5) & (_hw[1] < 0.5), mirror=mir, weights=hw)
    add_mesh(part('Fingers' + sfx, wfn=aw), HAND, 'skin', fmask=_hw[0] >= 0.5, mirror=mir, weights=hw)
    add_mesh(part('Thumb' + sfx, wfn=aw), HAND, 'skin', fmask=_hw[1] >= 0.5, mirror=mir, weights=hw)


def sword_and_scabbard(scab_mat='scabbard'):
    """左腰的劍與鞘 (scabbard 骨); 回傳鞘的座標系 MS"""
    P = part('Scabbard', 'scabbard', 'Gear')
    SG, ST = BONES['scabbard'][0], BONES['scabbard'][1]
    MS = frame(SG, ST - SG, (1, 0, 0))          # local z = 鞘尖方向, local x = 刃厚, local y = 刃寬
    loft(P, [(0, 0, 0.0, 0.011, 0.026), (0, 0, 0.60, 0.010, 0.021), (0, 0, 0.69, 0.008, 0.016)], scab_mat, seg=16, M=MS, n=2.6)
    loft(P, [(0, 0, -0.002, 0.0125, 0.0280), (0, 0, 0.045, 0.0125, 0.0275)], 'bronze', M=MS, seg=16, n=2.6, smooth=False)
    loft(P, [(0, 0, 0.14, 0.0125, 0.0265), (0, 0, 0.17, 0.0125, 0.0262)], 'bronze', M=MS, seg=16, n=2.6, smooth=False)
    box(P, (0.016, 0, 0.155), (0.012, 0.018, 0.022), 'bronze', M=MS)
    loft(P, [(0, 0, 0.63, 0.0112, 0.0212), (0, 0, 0.695, 0.010, 0.018), (0, 0, 0.712, 0.005, 0.009)], 'bronze', seg=16, M=MS, n=2.6)
    tube(P, [MS @ Vector((0.020, 0, 0.155)), Vector((0.215, -0.06, 0.95)), Vector((0.188, -0.03, 1.005))], 0.0045, 'leather_dark', seg=6)   # 佩帶

    P = part('Sword', 'scabbard', 'Weapons')     # 青銅長劍 (可另行綁到 prop 骨拔出)
    loft(P, [(0, 0, 0.0, 0.0035, 0.022), (0, 0, 0.50, 0.003, 0.018), (0, 0, 0.64, 0.002, 0.012), (0, 0, 0.68, 0.001, 0.002)],
         'blade', seg=8, M=MS, n=1.0, smooth=False)
    loft(P, [(0, 0, -0.020, 0.010, 0.030), (0, 0, -0.010, 0.012, 0.038), (0, 0, -0.001, 0.011, 0.030)], 'bronze', seg=12, M=MS, n=1.4, smooth=False)   # 劍格
    loft(P, [(0, 0, -0.020, 0.0105, 0.0125), (0, 0, -0.15, 0.0100, 0.0120)], 'leather_dark', seg=14, M=MS)
    for k in range(22):                                                                                  # 緱 (纏繩)
        z = -0.026 - k * 0.0056
        band(P, (0, 0), z - 0.0022, z + 0.0022, 0.0114, 0.0134, 'cord', M=MS, seg=14)
    loft(P, [(0, 0, -0.150, 0.012, 0.014), (0, 0, -0.156, 0.023, 0.025), (0, 0, -0.166, 0.022, 0.024), (0, 0, -0.169, 0.014, 0.016)],
         'bronze', seg=20, M=MS)                                                                         # 劍首
    return MS


def ration_bag(P, BC, k_size=1.0, hang=((-0.172, 0.150, 0.985), (-0.165, 0.138, 1.012))):
    """束口布袋; BC = 袋身中心, hang = 繫繩往腰帶的兩個點"""
    K = k_size

    def S_bag(u, v):
        th = 2 * pi * u
        z = BC.z + (-0.075 + 0.20 * v) * K
        r = lerp_tab([(0.0, 0.012), (0.12, 0.058), (0.40, 0.074), (0.70, 0.058), (0.83, 0.020), (0.90, 0.018), (1.0, 0.036)], v)[0] * K
        k = 1 + (0.05 + 0.25 * sstep(0.6, 0.9, v)) * folds(th, z, 6, 0.7)
        sag = 0.012 * (1 - v) ** 2
        return Vector((BC.x + r * k * cos(th) + 0.01 * v * K, BC.y + r * 0.84 * k * sin(th) - 0.008 * v * K, z - sag * (1 + 0.3 * sin(th * 2))))

    sheet(P, S_bag, 36, 24, 'sack', closed_u=True)
    top = Vector((BC.x + 0.009 * K, BC.y - 0.007 * K, BC.z + 0.095 * K))
    tube(P, [top + Vector((0.021 * K * cos(a), 0.018 * K * sin(a), 0.002 * sin(3 * a))) for a in [2 * pi * k / 14 for k in range(14)]],
         0.004, 'leather_dark', seg=5, closed=True)
    tube(P, [top + Vector((0, 0, 0.003))] + [Vector(q) for q in hang], 0.004, 'leather_dark', seg=5)


# ----------------------------------------------------------------------------
# 骨架 + 物件
# ----------------------------------------------------------------------------
arm = arm_data = None
colls = {}
PREFIX = 'Soldier'


def build_rig(prefix):
    """把 PARTS 裡的部件變成物件, 掛上骨架"""
    global arm, arm_data, root_coll, PREFIX
    PREFIX = prefix
    root_coll = bpy.data.collections.new(prefix)
    scene.collection.children.link(root_coll)
    colls = {}
    for g in ('Body', 'Heads', 'Gear', 'Weapons'):
        colls[g] = bpy.data.collections.new(prefix + '_' + g)
        root_coll.children.link(colls[g])

    arm_data = bpy.data.armatures.new(prefix + '_Rig')
    arm = bpy.data.objects.new(prefix + '_Rig', arm_data)
    root_coll.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for name, (h, t, par) in BONES.items():
        eb = arm_data.edit_bones.new(name)
        eb.head, eb.tail = h, t
        if par:
            eb.parent = arm_data.edit_bones[par]
        eb.use_connect = False
        d = (t - h).normalized()
        eb.align_roll(Vector((0, -1, 0)) if abs(d.z) > 0.6 else Vector((0, 0, 1)))
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.show_in_front = True
    arm_data.display_type = 'STICK'

    for P in PARTS.values():
        bm = P.bm
        bm.verts.ensure_lookup_table()
        if P.wfn:                                    # 蒙皮: 沒有明確權重的頂點用位置函式
            for v in bm.verts:
                dv = v[P.dl]
                if len(dv) == 0:
                    for g, w in P.wfn(v.co).items():
                        if w > 1e-4:
                            dv[P.gi(g)] = w
                tot = sum(dv.values())
                for k in dv.keys():
                    dv[k] = dv[k] / tot
        if P.soft:                                   # 半硬: 小零件以自己的中心取權重 (整片一起動), 大片的逐點取
            seen = set()
            bm.verts.index_update()
            for v0 in bm.verts:
                if v0.index in seen:
                    continue
                comp, stack = [], [v0]
                seen.add(v0.index)
                while stack:
                    v = stack.pop()
                    comp.append(v)
                    for e in v.link_edges:
                        w = e.other_vert(v)
                        if w.index not in seen:
                            seen.add(w.index)
                            stack.append(w)
                lo = Vector([min(v.co[k] for v in comp) for k in range(3)])
                hi = Vector([max(v.co[k] for v in comp) for k in range(3)])
                whole = P.soft((lo + hi) / 2) if (hi - lo).length < SOFT_PIECE else None
                for v in comp:
                    dv = v[P.dl]
                    dv.clear()
                    ws = whole or P.soft(v.co)
                    tot = sum(ws.values())
                    for g, w in ws.items():
                        if w > 1e-4:
                            dv[P.gi(g)] = w / tot
        if not getattr(P, 'wound', False):         # wound: 建的時候就把每一面的方向排好了 (開口的殼重算會猜錯)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        head = BONES[P.bone][0] if P.bone else Vector((0, 0, 0))
        rest = np.array([v.co[:] for v in bm.verts], dtype=np.float32)
        bmesh.ops.translate(bm, verts=bm.verts[:], vec=-head)
        me = bpy.data.meshes.new(P.name)
        bm.to_mesh(me)
        bm.free()
        ra = me.attributes.new('rest_pos', 'FLOAT_VECTOR', 'POINT')      # 材質用的固定座標 (不隨姿勢滑動)
        ra.data.foreach_set('vector', rest.ravel())
        if 'trim' not in P.mats:
            me.attributes.remove(me.attributes['pat'])
        if not any(m.startswith('skin_') for m in P.mats):
            me.attributes.remove(me.attributes['fuv'])
        if not any(m.startswith('skin') for m in P.mats):
            ca = me.color_attributes.get('Col')
            if ca:
                me.color_attributes.remove(ca)
        for m in P.mats:
            me.materials.append(MATS[m])
        ob = bpy.data.objects.new(P.name, me)
        colls[P.group].objects.link(ob)
        ob.parent = arm
        if P.wfn or P.soft:
            for g in P.groups:
                ob.vertex_groups.new(name=g)
            md = ob.modifiers.new('Armature', 'ARMATURE')
            md.object = arm
            ob.location = head
        else:
            b = arm_data.bones[P.bone]
            ob.parent_type = 'BONE'
            ob.parent_bone = P.bone
            ob.matrix_parent_inverse = (b.matrix_local @ T(0, b.length, 0)).inverted()
            ob.location = head


def recopy(src, name, bone_name, M):
    """同一個零件換一種擺法: 複製 src (世界座標套上 M), 改掛到 bone_name。展完 UV 之後才做, 貼圖和原件共用"""
    o = bpy.data.objects[src]
    me = o.data.copy()
    me.name = name
    head = arm_data.bones[bone_name].head_local
    me.transform(T(-head) @ M @ T(arm_data.bones[o.parent_bone].head_local))
    ob = bpy.data.objects.new(name, me)
    for c in o.users_collection:
        c.objects.link(ob)
    b = arm_data.bones[bone_name]
    ob.parent, ob.parent_type, ob.parent_bone = arm, 'BONE', bone_name
    ob.matrix_parent_inverse = (b.matrix_local @ T(0, b.length, 0)).inverted()
    ob.location = head
    ob['copy_of'] = src
    return ob


# ----------------------------------------------------------------------------
# 姿勢 / 動作
# ----------------------------------------------------------------------------
def apply_pose(pose):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        R = pb.bone.matrix_local.to_3x3()
        pb.rotation_quaternion = (R.inverted() @ pose.get(pb.name, I3) @ R).to_quaternion()
        pb.location = (0, 0, 0)
    for k, v in pose.items():                    # '<骨頭>_loc' = 該骨頭的位移 (世界軸)
        if k.endswith('_loc') and k[:-4] in arm.pose.bones:
            pb = arm.pose.bones[k[:-4]]
            pb.location = pb.bone.matrix_local.to_3x3().inverted() @ Vector(v)


def make_action(name, keys):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    prev = {}
    locs = {k[:-4] for _, pose in keys for k in pose if k.endswith('_loc')} | {'hips'}
    locs = [b for b in locs if b in arm.pose.bones]
    for fr, pose in keys:
        apply_pose(pose)
        for pb in arm.pose.bones:
            q = pb.rotation_quaternion.copy()
            if pb.name in prev and prev[pb.name].dot(q) < 0:
                q.negate()
                pb.rotation_quaternion = q
            prev[pb.name] = q
            pb.keyframe_insert('rotation_quaternion', frame=fr)
        for bn in locs:
            arm.pose.bones[bn].keyframe_insert('location', frame=fr)
    return act


def pose_strike_windup():
    p = base_stance(8, 12)
    p['hips_loc'] = p['hips_loc'] + Vector((0, 0.03, -0.02))
    p['spine'] = Rz(10) @ Rx(6)
    p['chest'] = Rz(16) @ Rx(6)
    p['head'] = Rz(-22) @ Rx(-8)
    p['thigh.R'] = Ry(8) @ Rx(-14); p['shin.R'] = Rx(26); p['foot.R'] = Rx(-12) @ Ry(-8) @ Rz(-12)
    p['thigh.L'] = Ry(-8) @ Rx(10); p['shin.L'] = Rx(8); p['foot.L'] = Rx(-18) @ Ry(8) @ Rz(25)
    arm_pose(p, 1, (0.75, 0.45, 0.35), (-0.25, 0.10, 1.0), (0.10, 0.55, 0.85), roll=90)
    arm_pose(p, -1, (-0.50, -0.30, -0.85), (-0.30, -0.80, -0.30), (0.45, -0.85, -0.10))
    return p


def pose_strike_hit():
    p = base_stance(8, 12)
    p['hips_loc'] = p['hips_loc'] + Vector((0, -0.10, -0.07))
    p['spine'] = Rz(-12) @ Rx(-12)
    p['chest'] = Rz(-18) @ Rx(-12)
    p['head'] = Rz(22) @ Rx(14)
    p['thigh.L'] = Ry(-6) @ Rx(-38); p['shin.L'] = Rx(42); p['foot.L'] = Rx(-4) @ Rz(8)
    p['thigh.R'] = Ry(8) @ Rx(22); p['shin.R'] = Rx(14); p['foot.R'] = Rx(-36) @ Rz(-30)
    arm_pose(p, 1, (0.30, -0.85, -0.35), (0.05, -0.90, -0.45), (-0.10, -0.80, 0.55), roll=90)
    arm_pose(p, -1, (-0.55, 0.40, -0.75), (-0.50, 0.10, -0.85), (-0.50, -0.80, -0.30))
    return p


def pose_idle():
    """手放下: 自然站立, 雙臂垂在身側"""
    p = base_stance(4, 8)
    for s in (1, -1):
        arm_pose(p, s, (s * 0.16, 0.02, -1), (s * 0.10, -0.12, -1), (0, -1, -0.12))
    return p


def pose_arms_level(front=False):
    """平舉手: 側平舉 (front=True 為前平舉)"""
    p = base_stance(4, 8)
    for s in (1, -1):
        if front:
            arm_pose(p, s, (s * 0.10, -1, 0.02), (s * 0.04, -1, 0.02), (-s, 0, 0))
        else:
            arm_pose(p, s, (s, 0, 0.02), (s, 0, 0.02), (0, -1, 0))
    return p


def pose_arms_up():
    """舉手: 雙臂上舉過頭, 手心朝前"""
    p = base_stance(4, 8)
    for s, sfx in ((1, '.L'), (-1, '.R')):
        p['shoulder' + sfx] = Ry(-s * 16)
        arm_pose(p, s, (s * 0.30, 0, 1), (s * 0.10, -0.06, 1), (-s, 0, 0))
    return p


def pose_crouch():
    """蹲下: 深蹲, 腳掌貼地, 上身前傾, 甲裙搭在大腿上"""
    a, b = 82.0, 118.0
    p = {}
    for s, sfx in ((1, '.L'), (-1, '.R')):
        p['thigh' + sfx] = Rz(s * 20) @ Rx(-a)
        p['shin' + sfx] = Rx(b)
        p['foot' + sfx] = Rx(a - b)
        p['tasset' + sfx] = Rx(a * 0.5)
    ank = fk(p)['foot.L'] @ BONES['foot.L'][0]
    p['hips_loc'] = Vector((0, -ank.y, ANKLEZ - ank.z))
    p['flap_front'] = Rx(-52)
    p['flap_back'] = Rx(6)
    p['spine'] = Rx(16)
    p['chest'] = Rx(10)
    p['head'] = Rx(-22)
    for s in (1, -1):
        arm_pose(p, s, (s * 0.30, -0.55, -1), (-s * 0.12, -1, -0.25), (0, 0, 1))
    return p


def mirror_pose(pose):
    """左右鏡射一個姿勢 (左手持械的動作 -> 右手)"""
    Mx = Matrix.Diagonal((-1, 1, 1))
    out = {}
    for k, v in pose.items():
        if k == 'hips_loc':
            out[k] = Vector((-v.x, v.y, v.z))
            continue
        k2 = k[:-2] + ('.R' if k.endswith('.L') else '.L') if k[-2:] in ('.L', '.R') else k
        out[k2] = Mx @ v @ Mx
    return out


def _ground(p, lift=0.0):
    """把 hips 上下移到最低的那隻腳 (腳踝或腳尖) 剛好踩在地上"""
    p['hips_loc'] = Vector((p.get('hips_loc', Vector((0, 0, 0))).x, p.get('hips_loc', Vector((0, 0, 0))).y, 0.0))
    F = fk(p)
    low = min(min((F['foot' + sfx] @ BONES['foot' + sfx][0]).z - ANKLEZ, (F['foot' + sfx] @ BONES['foot' + sfx][1]).z - 0.02) for sfx in ('.L', '.R'))
    p['hips_loc'] = p['hips_loc'] + Vector((0, 0, lift - low))
    return p


def p_place(pose, name, M):
    """把骨頭擺到世界矩陣 M (rest 座標 -> 姿勢後的世界座標): 同時設旋轉和位移"""
    h, par = Vector(BONES[name][0]), BONES[name][2]
    X = (fk(pose)[par].inverted() @ M) if par else M
    R = X.to_3x3()
    pose[name] = R
    pose[name + '_loc'] = X.translation - h + R @ h


def _grip(s):
    return Vector((s * GRIP[0], GRIP[1], GRIP[2]))


def keep_above(p, ends, floor=0.0):
    """兵器的兩端不低於地面: 太低就讓兵器沿握把軸在手裡滑動。
    ends = (左, 右), 各為 None 或 (握點到尾端, 握點到前端) 的長度"""
    for s, e in ((1, ends[0]), (-1, ends[1])):
        if not e:
            continue
        sfx = '.L' if s > 0 else '.R'
        p.pop('prop' + sfx + '_loc', None)
        F = fk(p)
        M, g = F['prop' + sfx], _grip(s)
        ax = (M.to_3x3() @ Vector((0, -1, 0))).normalized()
        low = min((M @ (g + Vector((0, e[0], 0)))).z, (M @ (g - Vector((0, e[1], 0)))).z)
        if low < floor and abs(ax.z) > 0.2:
            d = max(-0.45, min(0.45, (floor - low) / ax.z))
            p['prop' + sfx + '_loc'] = F['hand' + sfx].to_3x3().inverted() @ (ax * d)
    return p


def _ground_body(p, k=1.0):
    """把 hips 上下移到全身最低的一點貼地 (腳、膝、髖、腹、胸、肩、肘、手、頭); k = 0 (站) .. 1 (趴): 腳踝可以貼地的程度"""
    hl = p.get('hips_loc', Vector((0, 0, 0)))
    p['hips_loc'] = Vector((hl.x, hl.y, 0.0))
    F = fk(p)
    pts = [('hips', (0, -0.005, 0.95), 0.150), ('spine', (0, -0.006, 1.12), 0.150), ('chest', (0, -0.006, 1.30), 0.152), ('head', (0, 0.004, 1.66), 0.125)]
    for s, sfx in ((1, '.L'), (-1, '.R')):
        pts += [('foot' + sfx, BONES['foot' + sfx][0], ANKLEZ + (0.045 - ANKLEZ) * k), ('foot' + sfx, BONES['foot' + sfx][1], 0.02),
                ('shin' + sfx, BONES['shin' + sfx][0], 0.062), ('upper_arm' + sfx, (s * SH, 0, AZ), 0.085), ('forearm' + sfx, (s * EL, 0, AZ), 0.050),
                ('hand' + sfx, (s * (WR + 0.06), 0, AZ), 0.030)]
    low = min((F[b] @ Vector(q)).z - r for b, q, r in pts)
    p['hips_loc'] = Vector((hl.x, hl.y, -low))
    return p


def pose_gait(ready, t, run=False, swing=(6.0, 6.0), ends=(None, None)):
    """原地的走 / 跑循環: t = 0..1 一個循環 (左腳在 t = 0.25 邁到最前); 手臂沿用持械站姿, 只加小幅擺動
    swing = (左, 右) 手臂前後擺的角度, 空著的那隻手可以給大一點; ends 見 keep_above (長柄的鐏不穿地)"""
    A, K0, K1, lean, tw = (38.0, 14.0, 92.0, 9.0, 7.0) if run else (23.0, 4.0, 52.0, 2.0, 4.0)
    p = dict(ready)
    for s, sfx, ph in ((1, '.L', t), (-1, '.R', t + 0.5)):
        w = 2 * pi * ph
        th = -A * sin(w) - (8.0 if run else 2.0)                       # 大腿: 負 = 往前
        kn = K0 + K1 * max(0.0, cos(w)) ** 1.4 + (10.0 if run else 4.0) * max(0.0, sin(w)) ** 2      # 擺盪期屈膝, 著地時微屈
        ft = max(-24.0, min(30.0, -0.75 * (th + kn))) + (16.0 if run else 9.0) * max(0.0, -sin(w)) ** 2 * max(0.0, -cos(w + 0.6))
        p['thigh' + sfx] = Ry(-s * 3) @ Rx(th)
        p['shin' + sfx] = Rx(kn)
        p['foot' + sfx] = Rx(ft) @ Rz(s * 6)
        p['tasset' + sfx] = Rx(-th * 0.45 if th < 0 else -th * 0.15)   # 甲裙垂著, 不跟大腿抬到底
    wl = 2 * pi * t
    p['flap_front'] = Rx(-abs(sin(wl)) * A * 0.45 - (6 if run else 0))
    p['flap_back'] = Rx(abs(sin(wl)) * A * 0.30 + (4 if run else 0))
    p['spine'] = Rx(lean) @ Rz(tw * 0.4 * sin(wl)) @ ready.get('spine', I3)
    p['chest'] = Rx(lean * 0.4) @ Rz(tw * 0.6 * sin(wl)) @ ready.get('chest', I3)
    p['head'] = Rx(-lean * 0.9) @ Rz(-tw * sin(wl)) @ ready.get('head', I3)
    for s, sfx, ph, amp in ((1, '.L', t, swing[0]), (-1, '.R', t + 0.5, swing[1])):
        p_world(p, 'upper_arm' + sfx, Rx(amp * (1.6 if run else 1.0) * sin(2 * pi * ph)))
    p['hips_loc'] = Vector((0.012 * sin(wl), 0, 0))
    return keep_above(_ground(p, (0.05 if run else 0.0) * (0.5 - 0.5 * cos(2 * wl))), ends)


def pose_hit(ready, ends=(None, None)):
    """受擊: 上身後仰、屈膝退半步"""
    p = dict(ready)
    p['hips_loc'] = Vector((0, 0.07, 0))
    p['spine'] = Rx(-9) @ Rz(7) @ ready.get('spine', I3)
    p['chest'] = Rx(-11) @ Rz(9) @ ready.get('chest', I3)
    p['neck'] = Rx(8)
    p['head'] = Rx(12) @ Rz(-10) @ ready.get('head', I3)
    p['thigh.L'] = Ry(-6) @ Rx(-16); p['shin.L'] = Rx(30); p['foot.L'] = Rx(-14) @ Rz(10)
    p['thigh.R'] = Ry(7) @ Rx(6); p['shin.R'] = Rx(16); p['foot.R'] = Rx(-20) @ Rz(-12)
    for s, sfx in ((1, '.L'), (-1, '.R')):
        p_world(p, 'upper_arm' + sfx, Ry(-s * 10) @ Rx(-8))
    return keep_above(_ground(p), ends)


def pose_fall(ready, k, drop=(None, None)):
    """往前倒: 膝蓋發軟跪下 (k ≈ 0.45), 再往前趴倒 (k = 1)。趴平時頭朝 -Y, 腳大致留在原地 —— 背後的箭箙、弓、糧袋都朝上, 不會壓進地面。
    drop = (左, 右): 各為 None (兵器留在手上) 或落地後繞握把軸翻轉的角度 —— 兵器脫手, 平躺在手邊的地上"""
    p = dict(ready)
    a, b = sstep(0.0, 0.45, k), sstep(0.38, 0.95, k)
    p['hips'] = Rx(16 * a + 72 * b)
    for s, sfx, dth, dkn, kn1 in ((1, '.L', -6.0, 8.0, 4.0), (-1, '.R', 0.0, 0.0, 14.0)):
        th = (-41 + dth) * a * (1 - b) - 3 * b
        kn = (112 + dkn) * a * (1 - b) + kn1 * b
        p['thigh' + sfx] = Ry(-s * (4 + 5 * b)) @ Rx(th)
        p['shin' + sfx] = Rx(kn)
        p['foot' + sfx] = Rx(10 * a * (1 - b) + 60 * b) @ Rz(s * 10)
        p['tasset' + sfx] = Rx(-th * 0.40)
    p['flap_front'] = Rx(-34 * a * (1 - b))
    p['flap_back'] = Rx(0)
    p['spine'] = Rx(12 * a * (1 - b) - 3 * b)
    p['chest'] = Rx(10 * a * (1 - b) - 3 * b) @ Rz(8 * b)
    p['neck'] = Rx(-5 * b)
    p['head'] = Rx(8 * a * (1 - b) - 6 * b) @ Rz(60 * b)
    if k > 0.30:                                                                # 手往前撐, 最後攤在頭的兩側
        f = sstep(0.30, 0.92, k)
        for s, u1, f1 in ((1, (0.86, -0.46, -0.28), (-0.30, -0.95, -0.16)), (-1, (-0.58, -0.78, -0.28), (-0.04, -1.0, -0.16))):
            u0, f0 = Vector((s * 0.42, -0.72, -0.55)), Vector((s * 0.08, -0.90, -0.42))
            arm_pose(p, s, u0.lerp(Vector(u1), f), f0.lerp(Vector(f1), f), Vector((-s, 0.0, 0.12 * (1 - f))))
    sg, st = Vector(BONES['scabbard'][0]), Vector(BONES['scabbard'][1])        # 劍鞘順著腿貼在身側, 不翹在半空
    p['scabbard'] = I3.lerp((st - sg).normalized().rotation_difference(Vector((0.26, 0.12, -1.0)).normalized()).to_matrix(), b)
    p['hips_loc'] = Vector((0, -0.16 * a - 0.54 * b, 0))
    p = _ground_body(p, k)
    if k > 0.30 and (drop[0] is not None or drop[1] is not None):
        Ff = fk(p if k >= 1.0 else pose_fall(ready, 1.0))
        F = fk(p)
        f = sstep(0.30, 0.80, k) ** 1.5
        for s, roll in ((1, drop[0]), (-1, drop[1])):
            if roll is None:
                continue
            sfx = '.L' if s > 0 else '.R'
            g = _grip(s)
            H = Ff['hand' + sfx] @ g
            tgt = T(H.x + s * 0.13, H.y + 0.22, 0.03) @ Rz(s * 8, 4) @ Ry(roll, 4) @ T(-g)
            p_place(p, 'prop' + sfx, tgt if f >= 1.0 else F['prop' + sfx].lerp(tgt, f))
    return p


def common_actions(ready, swing=(6.0, 6.0), drop=(None, None), ends=(None, None)):
    """所有兵種共用的動作; ready = 該兵種持械站姿; swing = 走 / 跑時 (左, 右) 手臂擺動的角度;
    drop = 倒地時 (左, 右) 手的兵器落地後翻轉的角度 (None = 留在手上); ends = (左, 右) 手兵器的 (尾端, 前端) 長度, 走跑受擊時不穿地"""
    IDLE, LEVEL, FRONT, UP, CROUCH = pose_idle(), pose_arms_level(), pose_arms_level(True), pose_arms_up(), pose_crouch()
    arm.animation_data_create()
    make_action('Arms_Raise', [(1, IDLE), (8, LEVEL), (16, UP), (24, UP)])           # 舉手
    make_action('Arms_Level', [(1, IDLE), (12, LEVEL), (20, LEVEL)])                 # 平舉手 (側平舉)
    make_action('Arms_Front', [(1, IDLE), (12, FRONT), (20, FRONT)])                 # 平舉手 (前平舉)
    make_action('Arms_Down', [(1, UP), (9, LEVEL), (16, IDLE), (24, IDLE)])          # 手放下
    make_action('Crouch', [(1, IDLE), (14, CROUCH), (24, CROUCH)])                   # 蹲下
    make_action('Idle', [(1, IDLE)])
    make_action('TPose', [(1, {})])
    make_action('Stand_Ready', [(1, ready)])
    make_action('Walk', [(1 + 2 * k, pose_gait(ready, k / 16, False, swing, ends)) for k in range(17)])  # 原地走, 1–33 循環 (33 = 1)
    make_action('Run', [(1 + k, pose_gait(ready, k / 20, True, swing, ends)) for k in range(0, 21, 2)])  # 原地跑, 1–21 循環 (21 = 1)
    HIT = pose_hit(ready, ends)
    make_action('Hit', [(1, ready), (5, HIT), (9, HIT), (18, ready)])                                   # 受擊
    make_action('Death', [(1, ready), (5, HIT)] + [(5 + 3 * k, pose_fall(ready, k / 9, drop)) for k in range(1, 10)]
                + [(40, pose_fall(ready, 1.0, drop))])                                                  # 受擊後跪下, 往前趴倒; 兵器脫手
    scene.frame_start, scene.frame_end = 1, 32
    scene.frame_set(1)


# ----------------------------------------------------------------------------
# 程序化材質 (只用在 .blend / Cycles; GLB 匯出的是上面的純色版)
# ----------------------------------------------------------------------------
def _set(node, key, val):
    try:
        node.inputs[key].default_value = val
    except Exception:
        pass


def shade(name, var=0.18, nscale=35.0, bump=0.25, bscale=220.0, rvar=0.12, bevel=0.0, island=0.0,
          stretch=None, second=None, sss=0.0, dirt=0.0, mud=0.0, ao=0.0, edge=None, weave=0.0, coat=0.0, pores=0.0, photo=None):
    """var: 大尺度明暗變化; bump: 細凹凸; bevel: 圓角; island: 每片甲片亂數明暗; stretch: 紋理座標縮放 (木紋);
    second: (顏色, 粗糙, 金屬, 門檻) 第二種材質以雜訊混入 (銅鏽); ao: 縫隙變暗; edge: (顏色, 量) 稜角磨損;
    weave: 織紋密度; coat: 漆面亮層; pores: 毛孔"""
    m = MATS[name]
    rgb, rough, metal = MAT_BASE[name]
    nt = m.node_tree
    b = principled(m)
    L = nt.links.new
    co = nt.nodes.new('ShaderNodeAttribute')
    co.attribute_name = 'rest_pos'
    raw = co.outputs['Vector']
    vec = raw
    if stretch:
        mp = nt.nodes.new('ShaderNodeMapping')
        mp.inputs['Scale'].default_value = stretch
        L(vec, mp.inputs['Vector'])
        vec = mp.outputs['Vector']

    def noise(scale, detail=5.0, rough_=0.6):
        n = nt.nodes.new('ShaderNodeTexNoise')
        _set(n, 'Scale', scale); _set(n, 'Detail', detail); _set(n, 'Roughness', rough_)
        L(vec, n.inputs['Vector'])
        return n.outputs[0]

    def maprange(src, lo, hi, a=0.25, b_=0.75):
        r = nt.nodes.new('ShaderNodeMapRange')
        r.inputs[1].default_value, r.inputs[2].default_value = a, b_
        r.inputs[3].default_value, r.inputs[4].default_value = lo, hi
        L(src, r.inputs[0])
        return r.outputs[0]

    def mix(fac, a, bcol, blend='MIX'):
        x = nt.nodes.new('ShaderNodeMix')
        x.data_type = 'RGBA'
        x.blend_type = blend
        for sock, val in ((x.inputs[0], fac), (x.inputs[6], a), (x.inputs[7], bcol)):
            if hasattr(val, 'node'):
                L(val, sock)
            else:
                sock.default_value = val
        return x.outputs[2]

    def math(op, a, b_):
        n = nt.nodes.new('ShaderNodeMath')
        n.operation = op
        for sock, val in ((n.inputs[0], a), (n.inputs[1], b_)):
            if hasattr(val, 'node'):
                L(val, sock)
            else:
                sock.default_value = val
        return n.outputs[0]

    n1 = noise(nscale)
    existing = b.inputs['Base Color'].links[0].from_socket if b.inputs['Base Color'].is_linked else None
    if existing is None:
        col = mix(maprange(n1, 0.0, 1.0), (*[c * (1 - var) for c in rgb], 1), (*[min(1, c * (1 + var)) for c in rgb], 1))
    else:
        col = existing
    if photo:                                    # 人像貼圖: 蓋在臉的正面, 邊緣用頂點色接回去
        fa = nt.nodes.new('ShaderNodeAttribute')
        fa.attribute_name = 'fuv'
        fs = nt.nodes.new('ShaderNodeSeparateXYZ')
        L(fa.outputs['Vector'], fs.inputs[0])
        ft = nt.nodes.new('ShaderNodeTexImage')
        ft.image = bpy.data.images.load(photo)
        ft.image.pack()                          # 包進 .blend, 換台機器開也找得到
        ft.extension = 'EXTEND'
        L(fa.outputs['Vector'], ft.inputs['Vector'])
        col = mix(fs.outputs['Z'], col, ft.outputs['Color'])
        existing = None                          # 貼圖本身已有膚色變化, 不再疊大尺度明暗
    val = None
    if island:
        geo = nt.nodes.new('ShaderNodeNewGeometry')
        val = maprange(geo.outputs['Random Per Island'], 1 - island, 1 + island, 0.0, 1.0)
    if dirt or val is not None or existing is not None:
        hsv = nt.nodes.new('ShaderNodeHueSaturation')
        L(col, hsv.inputs['Color'])
        if val is not None:
            L(val, hsv.inputs['Value'])
        elif existing is not None:
            L(maprange(n1, 1 - var, 1 + var), hsv.inputs['Value'])
        col = hsv.outputs[0]
    wsum = None
    if weave:                                    # 手紡麻紗: 經緯細而不勻, 加上粗細不一的紗節和洗舊的斑駁
        for ax in 'XYZ':
            w = nt.nodes.new('ShaderNodeTexWave')
            w.wave_type, w.bands_direction = 'BANDS', ax
            _set(w, 'Scale', weave); _set(w, 'Distortion', 3.5); _set(w, 'Detail', 2.0); _set(w, 'Detail Scale', 1.6)
            L(raw, w.inputs['Vector'])
            wsum = w.outputs[0] if wsum is None else math('ADD', wsum, w.outputs[0])
        col = mix(1.0, col, maprange(wsum, 0.84, 1.07, 0.5, 2.5), 'MULTIPLY')
        for sc in ((7.0, 7.0, 420.0), (420.0, 420.0, 7.0)):      # 紗節: 沿經、緯方向拉長的雜訊
            mp2 = nt.nodes.new('ShaderNodeMapping')
            mp2.inputs['Scale'].default_value = sc
            L(raw, mp2.inputs['Vector'])
            sl = nt.nodes.new('ShaderNodeTexNoise')
            _set(sl, 'Scale', 1.0); _set(sl, 'Detail', 2.0); _set(sl, 'Roughness', 0.6)
            L(mp2.outputs['Vector'], sl.inputs['Vector'])
            col = mix(1.0, col, maprange(sl.outputs[0], 0.80, 1.16, 0.25, 0.75), 'MULTIPLY')
            wsum = math('ADD', wsum, math('MULTIPLY', sl.outputs[0], 0.9))
        col = mix(1.0, col, maprange(noise(9.0, 4.0, 0.6), 0.80, 1.14, 0.25, 0.75), 'MULTIPLY')
        wsum = math('ADD', wsum, math('MULTIPLY', noise(55.0, 3.0, 0.6), 2.2))            # 細皺
    if dirt:
        col = mix(maprange(noise(nscale * 0.35, 6.0), 0.0, dirt), col, (0.05, 0.04, 0.03, 1))
    if mud:                                      # 越靠近地面越髒
        sx = nt.nodes.new('ShaderNodeSeparateXYZ')
        L(raw, sx.inputs[0])
        g = maprange(sx.outputs['Z'], 0.0, 1.0, mud, 0.0)
        col = mix(math('MULTIPLY', g, maprange(noise(18.0, 7.0, 0.7), 0.2, 1.3)), col, (0.085, 0.065, 0.045, 1))
    rsrc = maprange(noise(nscale * 3.1), rough - rvar, rough + rvar)
    if second:
        c2, r2, m2, thr = second
        f = maprange(noise(nscale * 0.8, 8.0, 0.7), 0.0, 1.0, thr - 0.06, thr + 0.06)
        col = mix(f, col, (*c2, 1))
        L(maprange(f, metal, m2, 0.0, 1.0), b.inputs['Metallic'])
        rr = nt.nodes.new('ShaderNodeMix'); rr.data_type = 'FLOAT'
        L(f, rr.inputs[0]); L(rsrc, rr.inputs[2]); rr.inputs[3].default_value = r2
        rsrc = rr.outputs[0]
    if edge:                                     # 稜角磨損: 圓角法線和原法線差得多的地方就是邊
        ecol, eamt = edge
        be = nt.nodes.new('ShaderNodeBevel')
        be.samples = 4
        _set(be, 'Radius', 0.0028)
        g2 = nt.nodes.new('ShaderNodeNewGeometry')
        dot = nt.nodes.new('ShaderNodeVectorMath')
        dot.operation = 'DOT_PRODUCT'
        L(be.outputs[0], dot.inputs[0]); L(g2.outputs['Normal'], dot.inputs[1])
        em = maprange(dot.outputs['Value'], 0.0, 1.0, 0.985, 0.90)
        fe = math('MULTIPLY', em, maprange(noise(nscale * 2.2, 6.0, 0.75), 0.0, eamt * 1.8, 0.35, 0.7))
        col = mix(fe, col, (*ecol, 1))
        rr = nt.nodes.new('ShaderNodeMix'); rr.data_type = 'FLOAT'
        L(fe, rr.inputs[0]); L(rsrc, rr.inputs[2]); rr.inputs[3].default_value = min(1.0, rough + 0.25)
        rsrc = rr.outputs[0]
    if ao:                                       # 縫隙、交疊處變暗 (烘進貼圖後就是手繪貼圖常見的陰影)
        an = nt.nodes.new('ShaderNodeAmbientOcclusion')
        an.samples = 4
        _set(an, 'Distance', 0.04)
        col = mix(1.0, col, maprange(an.outputs['AO'], 1 - ao, 1.0, 0.42, 0.90), 'MULTIPLY')
    L(col, b.inputs['Base Color'])
    L(rsrc, b.inputs['Roughness'])
    hsrc = noise(bscale, 6.0, 0.65)
    if wsum is not None:
        hsrc = math('ADD', math('MULTIPLY', hsrc, 0.5), math('MULTIPLY', wsum, 0.33))
    if pores:
        vo = nt.nodes.new('ShaderNodeTexVoronoi')
        _set(vo, 'Scale', pores)
        L(raw, vo.inputs['Vector'])
        hsrc = math('ADD', math('MULTIPLY', hsrc, 0.6), math('MULTIPLY', vo.outputs['Distance'], 0.8))
    bp = nt.nodes.new('ShaderNodeBump')
    _set(bp, 'Strength', bump); _set(bp, 'Distance', 0.002)
    L(hsrc, bp.inputs['Height'])
    if bevel:
        bv = nt.nodes.new('ShaderNodeBevel')
        bv.samples = 4
        _set(bv, 'Radius', bevel)
        L(bv.outputs[0], bp.inputs['Normal'])
    L(bp.outputs[0], b.inputs['Normal'])
    if coat:
        _set(b, 'Coat Weight', coat)
        _set(b, 'Coat Roughness', 0.18)
    if sss:
        _set(b, 'Subsurface Weight', sss)
        _set(b, 'Subsurface Radius', (0.012, 0.005, 0.003))
        _set(b, 'Subsurface Scale', 1.0)


def trim_pattern():
    """菱紋織錦: 深絳底、赭黃菱形回紋、上下各一道邊線"""
    m = MATS['trim']
    nt = m.node_tree
    L = nt.links.new
    at = nt.nodes.new('ShaderNodeAttribute')
    at.attribute_name = 'pat'
    sx = nt.nodes.new('ShaderNodeSeparateXYZ')
    L(at.outputs['Vector'], sx.inputs[0])

    def math(op, a, b_=0.0):
        n = nt.nodes.new('ShaderNodeMath')
        n.operation = op
        for sock, val in ((n.inputs[0], a), (n.inputs[1], b_)):
            if hasattr(val, 'node'):
                L(val, sock)
            else:
                sock.default_value = val
        return n.outputs[0]

    def mix(fac, a, b_):
        x = nt.nodes.new('ShaderNodeMix')
        x.data_type = 'RGBA'
        for sock, val in ((x.inputs[0], fac), (x.inputs[6], a), (x.inputs[7], b_)):
            if hasattr(val, 'node'):
                L(val, sock)
            else:
                sock.default_value = val
        return x.outputs[2]

    a = math('PINGPONG', math('MULTIPLY', sx.outputs['X'], 1 / 0.017), 1.0)
    b_ = math('PINGPONG', math('MULTIPLY', sx.outputs['Y'], 2.0), 1.0)
    t = math('SINE', math('MULTIPLY', math('ADD', a, b_), 9.5))
    e = math('PINGPONG', sx.outputs['Y'], 0.5)
    col = mix(math('GREATER_THAN', t, 0.1), (0.10, 0.018, 0.014, 1), (0.36, 0.20, 0.05, 1))
    col = mix(math('LESS_THAN', e, 0.17), col, (0.34, 0.19, 0.05, 1))
    col = mix(math('LESS_THAN', e, 0.10), col, (0.022, 0.020, 0.024, 1))
    L(col, principled(m).inputs['Base Color'])


def upgrade_materials(extra=None):
    trim_pattern()
    if extra:
        extra()
    shade('trim', var=0.14, nscale=30, bump=0.9, bscale=1400, rvar=0.03, dirt=0.30, mud=0.55, ao=0.6, weave=360)
    shade('trimcloth', var=0.2, nscale=30, bump=0.9, bscale=1400, rvar=0.03, dirt=0.3, ao=0.6, weave=360)
    shade('linen', var=0.12, nscale=30, bump=0.8, bscale=1400, rvar=0.03, dirt=0.35, ao=0.7, weave=384)
    for _n in ('beard', 'beard_grey'):
        shade(_n, var=0.40, nscale=700, bump=0.8, bscale=2600, rvar=0.12, ao=0.35)
    shade('skin', var=0.10, nscale=55, bump=0.35, bscale=1300, rvar=0.14, sss=0.03, ao=0.55, pores=1400, dirt=0.16)
    for tag in FACE_TEX:
        shade('skin_' + tag, var=0.10, nscale=55, bump=0.22, bscale=1300, rvar=0.14, sss=0.03, ao=0.40, pores=1400, dirt=0.06,
              photo=FACE_TEX[tag])
    for n in ('lacq1', 'lacq2', 'lacq3'):
        shade(n, var=0.28, nscale=90, bump=0.14, bscale=500, rvar=0.16, bevel=0.0010, island=0.16, dirt=0.45,
              ao=0.80, edge=((0.30, 0.17, 0.09), 0.55), coat=0.35)
    shade('cord', var=0.25, nscale=300, bump=0.6, bscale=2200, ao=0.6, dirt=0.35)
    shade('lacing', var=0.25, nscale=60, bump=0.4, bscale=400, ao=0.7)
    shade('cloth', var=0.18, nscale=14, bump=1.2, bscale=1400, rvar=0.03, dirt=0.40, mud=0.75, ao=0.65, weave=250)
    shade('trousers', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('sash', var=0.20, nscale=20, bump=0.8, bscale=1500, rvar=0.03, ao=0.6, weave=336)
    shade('sack', var=0.20, nscale=25, bump=1.0, bscale=900, rvar=0.03, dirt=0.4, ao=0.6, weave=192)
    shade('leather', var=0.32, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.32, mud=0.30,
          ao=0.7, edge=((0.30, 0.19, 0.11), 0.5))
    shade('leather_dark', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, mud=0.25,
          ao=0.7, edge=((0.20, 0.12, 0.07), 0.5))
    shade('scabbard', var=0.22, nscale=40, bump=0.1, bscale=400, rvar=0.12, bevel=0.001, dirt=0.3, ao=0.6,
          edge=((0.26, 0.15, 0.08), 0.5), coat=0.35)
    shade('helm', var=0.30, nscale=40, bump=0.40, bscale=260, rvar=0.16, bevel=0.0015, ao=0.75,
          second=((0.06, 0.13, 0.09), 0.68, 0.4, 0.58), edge=((0.55, 0.39, 0.15), 0.7))
    shade('patina', var=0.32, nscale=38, bump=0.40, bscale=260, rvar=0.16, bevel=0.0015, ao=0.7,
          second=((0.20, 0.12, 0.04), 0.42, 1.0, 0.57), edge=((0.50, 0.34, 0.12), 0.7))
    shade('bronze', var=0.28, nscale=45, bump=0.25, bscale=300, rvar=0.16, bevel=0.0012, ao=0.7,
          second=((0.05, 0.11, 0.075), 0.65, 0.5, 0.60), edge=((0.62, 0.44, 0.17), 0.7))
    shade('blade', var=0.22, nscale=70, bump=0.06, bscale=700, rvar=0.10, bevel=0.0008, ao=0.4,
          second=((0.06, 0.10, 0.07), 0.6, 0.6, 0.72), edge=((0.70, 0.55, 0.28), 0.8))
    shade('wood', var=0.34, nscale=60, bump=0.35, bscale=260, rvar=0.12, stretch=(1.0, 0.06, 1.0), bevel=0.001, ao=0.6, dirt=0.25)
    shade('wood_dark', var=0.32, nscale=60, bump=0.35, bscale=260, rvar=0.12, stretch=(1.0, 1.0, 0.06), ao=0.6)
    shade('hair', var=0.45, nscale=700, bump=0.8, bscale=2600, rvar=0.12, ao=0.5, second=((0.085, 0.075, 0.065), 0.6, 0.0, 0.60))
    shade('plume', var=0.4, nscale=120, bump=0.3, bscale=900, rvar=0.1, ao=0.6)
    shade('fletch', var=0.2, nscale=200, bump=0.5, bscale=1200, stretch=(1.0, 1.0, 0.1), dirt=0.3, ao=0.5)
    shade('string', var=0.15, nscale=300, bump=0.5, bscale=2500)
    shade('eye_white', var=0.05, nscale=200, bump=0.0, bscale=100, rvar=0.02, ao=0.5)


# ----------------------------------------------------------------------------
# 遊戲用貼圖: 展 UV -> 把程序化材質烘成貼圖 -> 換成貼圖材質後匯出 GLB
# ----------------------------------------------------------------------------
ATLAS = {}   # 名稱: (貼圖邊長, 物件名稱開頭) —— 由各兵種腳本以 set_atlas() 填入
HEAD_ATLAS = {'Head_' + t: (2048, ('Head_' + t,)) for t in FACE_TAGS}   # 每張臉各自一組貼圖


def set_atlas(atlas, heads=True):
    ATLAS.clear()
    if heads:
        ATLAS.update(HEAD_ATLAS)
    ATLAS.update(atlas)


def show_face(tag):
    for o in bpy.data.objects:
        if o.name.startswith('Head_'):
            o.hide_render = o.hide_viewport = o.name != 'Head_' + tag


def atlas_objects(prefixes):
    """名字以 prefixes 其中之一開頭的物件; 寫成 'Box$' 就要整個名字相同 (Box_Far 不算)"""
    whole, prefixes = {q[:-1] for q in prefixes if q.endswith('$')}, tuple(q for q in prefixes if not q.endswith('$'))
    obs = [o for o in bpy.data.objects if o.type == 'MESH' and (o.name in whole or o.name.split('.')[0].startswith(prefixes))]
    if 'Quiver' in prefixes and 'Quiver_Strap' not in prefixes:
        obs = [o for o in obs if o.name != 'Quiver_Strap']
    return obs


def _select(obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


def strand_uv(o):
    """鬍鬚的毛束有幾千根, 各自展開會把貼圖切碎: 全部疊在貼圖右緣同一條上 (橫向 = 毛寬, 縱向 = 根到尖), 其餘的縮進左邊"""
    me = o.data
    ids = [i for i, m in enumerate(me.materials) if m.name.startswith('beard') and m.name.endswith('_s')]
    if not ids:
        return
    uv = np.empty(len(me.loops) * 2, dtype=np.float32)
    me.uv_layers.active.data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 2)
    vi = np.empty(len(me.loops), dtype=np.int32)
    me.loops.foreach_get('vertex_index', vi)
    fu = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.attributes['fuv'].data.foreach_get('vector', fu)
    fu = fu.reshape(-1, 3)[vi]
    mi = np.empty(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get('material_index', mi)
    lt = np.empty(len(me.polygons), dtype=np.int32)
    me.polygons.foreach_get('loop_total', lt)
    s = np.isin(np.repeat(mi, lt), ids)
    lo, hi = uv[~s].min(0), uv[~s].max(0)
    uv[~s] = (uv[~s] - lo) / (hi - lo).max() * 0.965 + 0.002          # 毛束原本攤開的格子就空著
    uv[s] = np.stack([0.978 + 0.016 * fu[s, 0], 0.02 + 0.96 * fu[s, 1]], 1)
    me.uv_layers.active.data.foreach_set('uv', uv.ravel())


def unwrap_all():
    for gname, (size, prefixes) in ATLAS.items():
        obs = atlas_objects(prefixes)
        _select(obs)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=radians(66), island_margin=2.5 / size, area_weight=0.0,
                                 correct_aspect=True, scale_to_bounds=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        for o in obs:
            if o.name.startswith('Head_'):
                strand_uv(o)
        print('uv', gname, len(obs), 'objects')


def _feed(nt, src, dst):
    for l in list(dst.links):
        nt.links.remove(l)
    if src.is_linked:
        nt.links.new(src.links[0].from_socket, dst)
    else:
        dst.default_value = src.default_value


def _bake_setup(m, kind, img):
    nt = m.node_tree
    b = principled(m)
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    tn = nt.nodes.get('BAKE_IMG') or nt.nodes.new('ShaderNodeTexImage')
    tn.name = 'BAKE_IMG'
    tn.image = img
    for n in nt.nodes:
        n.select = False
    tn.select = True
    nt.nodes.active = tn
    if kind == 'normal':
        nt.links.new(b.outputs[0], out.inputs['Surface'])
        return
    em = nt.nodes.get('BAKE_EM') or nt.nodes.new('ShaderNodeEmission')
    em.name = 'BAKE_EM'
    if kind == 'color':
        _feed(nt, b.inputs['Base Color'], em.inputs['Color'])
    else:                                        # ORM: G = 粗糙度, B = 金屬度 (glTF 的排法)
        cc = nt.nodes.get('BAKE_CC') or nt.nodes.new('ShaderNodeCombineColor')
        cc.name = 'BAKE_CC'
        cc.inputs[0].default_value = 1.0
        _feed(nt, b.inputs['Roughness'], cc.inputs[1])
        _feed(nt, b.inputs['Metallic'], cc.inputs[2])
        for l in list(em.inputs['Color'].links):
            nt.links.remove(l)
        nt.links.new(cc.outputs[0], em.inputs['Color'])
    nt.links.new(em.outputs[0], out.inputs['Surface'])


BAKE_ALT = ('\0',)       # 可換零件的名稱開頭
BAKE_HIDE = {}            # 圖集 -> 烘這組時要藏起來的零件名稱開頭 (被這組取代的零件)
PALETTES = {}             # 換色版: 名稱 -> dict(remap={原材質: 換上的材質}, atlas={原圖集: 換色後的圖集})
#                           網格和 UV 不變, 只把底色重烘一張; 粗糙度 / 法線沿用原圖集那兩張


def swap_materials(obs, remap):
    """把物件材質欄裡的材質照 remap 換掉 (名稱 -> 名稱); 回傳 [(物件, 欄位, 原材質)] 供還原"""
    saved = []
    for o in obs:
        for i, m in enumerate(o.data.materials):
            if m and m.name in remap:
                saved.append((o, i, m))
                o.data.materials[i] = bpy.data.materials[remap[m.name]]
    return saved


def _bake_vis(gname, obs):
    for o in bpy.data.objects:               # 三張臉疊在同一處: 烘一張時把另外兩張藏起來
        if o.name.startswith('Head_'):
            o.hide_render = gname.startswith('Head_') and o not in obs or (not gname.startswith('Head_') and o.name != 'Head_A')
        elif o.type == 'MESH':               # 可換零件 (BAKE_ALT) 只在烘自己那組時出現, 免得在別的零件上留下陰影
            base = o.name.split('.')[0]
            o.hide_render = o not in obs and base.startswith(BAKE_ALT + BAKE_HIDE.get(gname, ()))


def bake_textures(samples=24):
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.render.bake.margin = 6
    scene.render.bake.use_clear = True
    scene.render.bake.use_selected_to_active = False
    arm_data.pose_position = 'REST'
    arm.hide_render = True
    baked = {}
    cache = os.path.join(OUT_DIR, 'tex_cache')
    os.makedirs(cache, exist_ok=True)
    only = [g for g in os.environ.get('BAKE_ONLY', '').split(',') if g]      # 只重烘這幾組, 其餘沿用 tex_cache
    for gname, (size, prefixes) in ATLAS.items():
        obs = atlas_objects(prefixes)
        if only and gname not in only and all(os.path.exists(os.path.join(cache, f'{gname}_{k}.png')) for k in ('color', 'orm', 'normal')):
            imgs = {}
            for kind in ('color', 'orm', 'normal'):
                img = bpy.data.images.load(os.path.join(cache, f'{gname}_{kind}.png'))
                img.name = f'{gname}_{kind}'
                if kind != 'color':
                    img.colorspace_settings.name = 'Non-Color'
                img.pack()
                imgs[kind] = img
            baked[gname] = imgs
            print('cached', gname, flush=True)
            continue
        obs = [o for o in obs if not o.get('copy_of')]          # 同一個零件換擺法的複製品, UV 和貼圖都用原件的
        _bake_vis(gname, obs)
        mats = {m for o in obs for m in o.data.materials}
        imgs = {}
        for kind in ('color', 'orm', 'normal'):
            img = bpy.data.images.new(f'{gname}_{kind}', size, size, alpha=False)
            if kind != 'color':
                img.colorspace_settings.name = 'Non-Color'
            imgs[kind] = img
            cut = []
            for m in mats:
                _bake_setup(m, kind, img)
                bc = principled(m).inputs['Base Color']
                if kind == 'normal' and bc.is_linked:        # 法線不需要算顏色 (省掉縫隙陰影的光線)
                    cut.append((m, bc.links[0].from_socket))
                    m.node_tree.links.remove(bc.links[0])
            scene.cycles.samples = samples if kind == 'color' else max(4, samples // 4)
            _select(obs)
            if kind == 'normal':
                bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
            else:
                bpy.ops.object.bake(type='EMIT')
            for m, src in cut:
                m.node_tree.links.new(src, principled(m).inputs['Base Color'])
            img.filepath_raw = os.path.join(cache, f'{gname}_{kind}.png')
            img.file_format = 'PNG'
            img.save()
            img.pack()
            print('baked', gname, kind, flush=True)
        for m in mats:
            _bake_setup(m, 'normal', imgs['normal'])
        baked[gname] = imgs
    for pal in PALETTES.values():                # 換色版: 同一組物件換上另一套材質, 只烘底色 (kinds 有 'orm' 時連粗糙度 / 金屬也重烘)
        kinds = pal.get('kinds', ('color',))
        for src, dst in pal['atlas'].items():
            size, prefixes = ATLAS[src]
            paths = {k: os.path.join(cache, f'{dst}_{k}.png') for k in kinds}
            imgs = {}
            if only and dst not in only and all(os.path.exists(q) for q in paths.values()):
                for k, path in paths.items():
                    img = bpy.data.images.load(path)
                    img.name = f'{dst}_{k}'
                    if k != 'color':
                        img.colorspace_settings.name = 'Non-Color'
                    img.pack()
                    imgs[k] = img
                print('cached', dst, flush=True)
            else:
                obs = atlas_objects(prefixes)
                _bake_vis(src, obs)
                saved = swap_materials(obs, pal['remap'])
                mats = {m for o in obs for m in o.data.materials}
                for k in kinds:
                    img = bpy.data.images.new(f'{dst}_{k}', size, size, alpha=False)
                    if k != 'color':
                        img.colorspace_settings.name = 'Non-Color'
                    for m in mats:
                        _bake_setup(m, k, img)
                    scene.cycles.samples = samples if k == 'color' else max(4, samples // 4)
                    _select(obs)
                    bpy.ops.object.bake(type='EMIT')
                    img.filepath_raw = paths[k]
                    img.file_format = 'PNG'
                    img.save()
                    img.pack()
                    imgs[k] = img
                    print('baked', dst, k, flush=True)
                for m in mats:
                    _bake_setup(m, 'normal', baked[src]['normal'])
                for o, i_, m in saved:
                    o.data.materials[i_] = m
            baked[dst] = {'color': imgs['color'], 'orm': imgs.get('orm', baked[src]['orm']), 'normal': baked[src]['normal']}
    arm_data.pose_position = 'POSE'
    show_face('A')
    return baked


def _baked_mat(gname, imgs):
    m = bpy.data.materials.new(gname)                 # 材質名 = 圖集名; 共用圖集的兵種 (臉、劍、灰綠袍系列) 材質同名, 進引擎可以合併
    b = principled(m)
    nt = m.node_tree
    L = nt.links.new

    def tex(kind):
        t = nt.nodes.new('ShaderNodeTexImage')
        t.image = imgs[kind]
        return t
    L(tex('color').outputs['Color'], b.inputs['Base Color'])
    sep = nt.nodes.new('ShaderNodeSeparateColor')
    L(tex('orm').outputs['Color'], sep.inputs[0])
    L(sep.outputs[1], b.inputs['Roughness'])
    L(sep.outputs[2], b.inputs['Metallic'])
    nm = nt.nodes.new('ShaderNodeNormalMap')
    L(tex('normal').outputs['Color'], nm.inputs['Color'])
    L(nm.outputs[0], b.inputs['Normal'])
    return m


def use_palette(name, on=True):
    """匯出換色版的兵種前後呼叫: 把用到原圖集材質的物件換成換色後的材質 (on=False 換回來)"""
    amap = PALETTES[name]['atlas']
    if not on:
        amap = {v: k for k, v in amap.items()}
    swap_materials([o for o in bpy.data.objects if o.type == 'MESH'], amap)


def use_baked_materials(baked):
    for pal in PALETTES.values():
        for dst in pal['atlas'].values():
            _baked_mat(dst, baked[dst]).use_fake_user = True
    for gname, (size, prefixes) in ATLAS.items():
        imgs = baked[gname]
        m = _baked_mat(gname, imgs)
        for o in atlas_objects(prefixes):
            me = o.data
            me.materials.clear()
            me.materials.append(m)
            me.polygons.foreach_set('material_index', [0] * len(me.polygons))
            ca = me.color_attributes.get('Col')
            if ca:
                me.color_attributes.remove(ca)
            me.update()


TEX_DIR = 'textures'            # 所有模型共用的貼圖資料夾: 同一張圖集 (臉、劍、灰綠袍、馬身...) 只存一份


def export_glb(path, obs, yup=True, anim=True):
    """renders/_full_*.glb (預覽用) 是內嵌貼圖的單一檔; 其餘匯出成 .gltf + .bin, 貼圖寫到 textures/ 共用"""
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    kw = dict(use_selection=True, export_animations=anim, export_animation_mode='ACTIONS', export_yup=yup,
              export_image_format='JPEG', export_jpeg_quality=88)
    if os.path.basename(path).startswith('_full'):
        bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', **kw)
    else:
        path = os.path.splitext(path)[0] + '.gltf'
        os.makedirs(os.path.join(OUT_DIR, TEX_DIR), exist_ok=True)
        bpy.ops.export_scene.gltf(filepath=path, export_format='GLTF_SEPARATE',
                                  export_texture_dir=os.path.relpath(os.path.join(OUT_DIR, TEX_DIR), os.path.dirname(path)), **kw)
    print('exported', os.path.relpath(path, OUT_DIR), flush=True)


SWORD_HAND = Matrix(((1, 0, 0, 0), (0, 0, 1, 0.085), (0, -1, 0, 0), (0, 0, 0, 1)))    # 劍: 握把中心在原點, 劍身朝骨頭 +Y


def finish(base, weapons, weapon_files, export_heads=True, shade_extra=None, cached=(), main=True, pre_save=None):
    """存 .blend (程序化材質) -> 烘貼圖 -> 匯出 GLB。
    base: 檔名 (base.blend / base.glb / renders/_full_base.glb); weapons: 不放進主檔的武器物件名稱;
    weapon_files: [(物件, 檔名, M)] 單獨匯出的武器, M = None 時用所掛骨頭的區域座標, 否則先套 M;
    cached: 沿用 tex_cache 既有貼圖的圖集 (和別的兵種共用的臉、劍)"""
    tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == 'MESH' for p in o.data.polygons)
    print('objects', len([o for o in bpy.data.objects if o.type == 'MESH']), 'tris', tris, 'bones', len(arm_data.bones))
    upgrade_materials(shade_extra)
    unwrap_all()
    show_face(UNIT_FACES.get(base, 'A')[0])
    if pre_save:
        pre_save()
    blend = os.path.join(OUT_DIR, base + '.blend')
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)          # .blend 保留程序化材質 (壓縮存檔, Blender 直接開得了)
    print('saved', blend)
    if os.environ.get('NOBAKE'):
        return
    for o in bpy.data.objects:
        o.hide_viewport = False
    if cached and not os.environ.get('BAKE_ONLY'):
        os.environ['BAKE_ONLY'] = ','.join(g for g in ATLAS if g not in cached)
    use_baked_materials(bake_textures(int(os.environ.get('BAKE_SPP', '24'))))
    for o in bpy.data.objects:
        o.hide_viewport = o.hide_render = False
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for d in ('renders', 'weapons', 'heads'):
        os.makedirs(os.path.join(OUT_DIR, d), exist_ok=True)
    arm.hide_render = False
    if main:
        export_glb(os.path.join(OUT_DIR, 'renders', '_full.glb' if base == 'wei_wuzu' else f'_full_{base}.glb'), [arm] + meshes)   # 全部疊在一起, 只給預覽圖用
        # 主檔: 身體 + 衣甲 + 盔 + 預設的臉 (faces.json 的第一張); 不含武器
        export_glb(os.path.join(OUT_DIR, base + '.glb'), [arm] + [o for o in meshes if o.name not in weapons and (not o.name.startswith('Head_') or o.name == 'Head_' + UNIT_FACES[base][0])])
    if export_heads:   # 臉: 同一副骨架 + 那張臉的蒙皮網格 (骨頭名稱和主檔相同, 換臉 = 換掉 Head_* 這個網格)
        for tag in FACE_TAGS:
            export_glb(os.path.join(OUT_DIR, 'heads', f'head_{tag.lower()}.glb'), [arm, bpy.data.objects['Head_' + tag]], anim=False)
    # 武器單獨匯出: 座標就是所掛骨頭的區域座標, 放到該骨頭底下、位移旋轉歸零即可對位
    for oname, fname, M in weapon_files:
        ob = bpy.data.objects[oname]
        b = arm_data.bones[ob.parent_bone]
        me = ob.data.copy()
        to_world = T(b.head_local)
        me.transform((M @ to_world) if M is not None else (b.matrix_local.inverted() @ to_world))
        tmp = bpy.data.objects.new(fname, me)
        scene.collection.objects.link(tmp)
        sub, fname_ = fname.split('/') if '/' in fname else ('weapons', fname)            # 'parts/xxx' -> parts/xxx.gltf
        os.makedirs(os.path.join(OUT_DIR, sub), exist_ok=True)
        tmp.name = fname_
        export_glb(os.path.join(OUT_DIR, sub, fname_ + '.glb'), [tmp], yup=False, anim=False)
        bpy.data.objects.remove(tmp)
    if main:
        print('DONE', flush=True)


# =============================================================================
# 可選零件 (各兵種共用): 背上的箭箙、束髮髻、弓; 御車 / 持弓姿勢
# =============================================================================
def quiver_strap(P, mat_name='leather', off=0.013, flip=False):
    """箭箙背帶: 右肩 -> 左腰, 繞背一圈 (flip: 左肩 -> 右腰)"""
    pts, nrms = [], []

    def _s(u, z):
        q = torso_at(u, z, off)
        pts.append(q)
        nrms.append(Vector((q.x, q.y, 0)).normalized())

    for i in range(17):
        t = i / 16
        _s(0.645 + 0.355 * t, 1.415 - 0.325 * t)
    for i in range(1, 17):
        t = i / 16
        _s(0.375 * t, 1.09 + 0.325 * t)
    pts.append(Vector((-0.118, 0.012, 1.458))); nrms.append(Vector((-0.45, 0, 1)).normalized())
    q = torso_at(0.80, 1.415 - 0.325 * (0.155 / 0.355), off + 0.005)
    if flip:
        pts = [Vector((-v.x, v.y, v.z)) for v in pts][::-1]
        nrms = [Vector((-v.x, v.y, v.z)) for v in nrms][::-1]
        q = Vector((-q.x, q.y, q.z))
    bound_strap(P, pts, nrms, 0.034, 0.006, mat_name, closed=True)
    box(P, (0, 0, 0), (0.044, 0.008, 0.034), 'bronze',
        M=T(q) @ Rz(math.degrees(math.atan2(q.y, q.x)) + 90, 4) @ Ry(38 if flip else -38, 4))   # 帶扣


def back_quiver(P, mat_name='leather', arrows=9, seed=4, ends=None):
    """背上的箭箙 (quiver 骨) 與箭; ends = (箙口, 箙底) 可改掛在別處"""
    rnd = random.Random(seed)
    QT, QB = ends if ends else (BONES['quiver'][0], BONES['quiver'][1])
    QT, QB = Vector(QT), Vector(QB)
    QL = (QT - QB).length
    MQ = frame(QB, QT - QB, (1, 0, 0.4))
    loft(P, [(0, 0, 0.0, 0.030, 0.026), (0, 0, 0.012, 0.046, 0.038), (0, 0, 0.03, 0.050, 0.041), (0, 0, QL - 0.03, 0.055, 0.045),
             (0, 0, QL, 0.058, 0.047), (0, 0, QL - 0.004, 0.053, 0.042), (0, 0, QL - 0.06, 0.050, 0.040)], mat_name, seg=28, M=MQ, caps=(True, True))
    for z in (0.07, QL * 0.5, QL - 0.04):
        band(P, (0, 0), z - 0.011, z + 0.011, 0.0535 + 0.005 * z / QL, 0.044 + 0.004 * z / QL, 'leather_dark', M=MQ, seg=28)
    for k in range(arrows):
        ang = 2 * pi * k / arrows + rnd.uniform(-0.3, 0.3)
        rr = rnd.uniform(0.010, 0.034)
        Ma = MQ @ T(rr * cos(ang), rr * 0.72 * sin(ang), 0.25) @ Rx(rnd.uniform(-3.5, 3.5), 4) @ Ry(rnd.uniform(-3.5, 3.5), 4)
        alen = QL - 0.25 + rnd.uniform(0.13, 0.20)
        loft(P, [(0, 0, 0, 0.0034, 0.0034), (0, 0, alen, 0.0034, 0.0034), (0, 0, alen + 0.006, 0.0042, 0.0042)], 'wood', seg=6, M=Ma)
        for q in range(3):
            Mf = Ma @ Rz(120 * q + 20 * k, 4)
            vs = [P.bm.verts.new(Mf @ Vector(c)) for c in ((0, 0.0034, alen - 0.105), (0, 0.016, alen - 0.085), (0, 0.016, alen - 0.020), (0, 0.0034, alen - 0.008))]
            _finish(P, [P.bm.faces.new(vs)], 'fletch', False)                                        # 箭羽


HAIR_TAB = [(1.500, 0.064, 0.074), (1.518, 0.076, 0.088), (1.535, 0.088, 0.101), (1.560, 0.095, 0.110), (1.610, 0.0985, 0.1140),
            (1.668, 0.0975, 0.1135), (1.690, 0.0935, 0.1085), (1.710, 0.0850, 0.0985), (1.727, 0.0710, 0.0825), (1.738, 0.0520, 0.0600),
            (1.744, 0.0300, 0.0340), (1.7465, 0.0030, 0.0030)]
HAIRLINE = [(-90, 1.684), (-60, 1.676), (-38, 1.644), (-18, 1.606), (4, 1.598), (22, 1.560), (42, 1.530), (90, 1.512)]   # 髮際線: 角度 (-90 = 正前, 90 = 正後) -> 高度


def helmet_frame():
    """盔 / 髮的設計座標 -> 世界 (所有頭上的東西共用)"""
    return T(HC + Vector((0, 0, 0.006))) @ Matrix.Scale(HEAD_S / 1.15, 4) @ T(0, 0, -1.602)


def hair_topknot(P, HM, HY=0.004, band=None, tails=True, grow=0.0):
    """束髮: 貼著頭皮往上梳的頭髮 + 頭頂的髮髻。band = 額上頭巾的材質名稱 (None = 不戴), tails = 頭巾在腦後打結垂下的兩條帶尾"""
    def low(a_deg):
        a = a_deg if a_deg <= 90 else 180 - a_deg
        a = max(-90.0, min(90.0, a))
        for (a0, z0), (a1, z1) in zip(HAIRLINE, HAIRLINE[1:]):
            if a <= a1:
                t = (a - a0) / (a1 - a0)
                t = t * t * (3 - 2 * t)
                return z0 + (z1 - z0) * t
        return HAIRLINE[-1][1]

    def S(u, v):
        a_deg = -90 + 360 * u
        z = low(a_deg) + (1.7465 - low(a_deg)) * v
        rx, ry = lerp_tab(HAIR_TAB, z)
        a = radians(a_deg)
        return HM @ Vector(((rx + grow) * cos(a), HY + 0.008 * max(0.0, 1.61 - z) / 0.1 + (ry + grow) * sin(a), z))
    sheet(P, S, 56, 18, 'hair', closed_u=True, thick=0.003)
    loft(P, [(0, HY, 1.735, 0.025, 0.027), (0, HY, 1.768, 0.022, 0.024)], 'hair', seg=14, M=HM)
    band_(P, HM, HY, 1.756, 1.766, 0.0245, 0.0265, 'wrap')                                           # 束髮的布條
    BUN = Vector((0, HY + 0.004, 1.788))
    sphere(P, BUN, 0.030, 'hair', seg=16, rings=9, scale=(1.0, 1.08, 0.80), M=HM)
    for k, (ax, ay, rr) in enumerate(((0, 0, 0.026), (38, 0, 0.024), (-38, 0, 0.024), (0, 40, 0.023), (0, -40, 0.023))):   # 盤繞的髮束
        MBun = HM @ T(BUN + Vector((0, 0, 0.002))) @ Rx(ax, 4) @ Ry(ay, 4)
        tube(P, [(rr * cos(t), rr * 1.06 * sin(t), 0.004 * sin(3 * t + k)) for t in [2 * pi * j / 16 for j in range(16)]],
             [(0.0075, 0.0085)] * 16, 'hair', seg=6, closed=True, M=MBun)
    if band:                                                                                         # 頭巾: 壓在髮際的寬布帶
        g = grow
        loft(P, [(0, HY, 1.652, 0.1000 + g, 0.1160 + g), (0, HY, 1.656, 0.1025 + g, 0.1185 + g), (0, HY, 1.696, 0.0965 + g, 0.1120 + g),
                 (0, HY, 1.700, 0.0935 + g, 0.1090 + g)], band, seg=40, caps=(False, False), M=HM)
        if tails:
            sphere(P, Vector((0, HY + 0.119, 1.664)), 0.014, band, seg=10, rings=6, scale=(1.3, 0.8, 1.0), M=HM)   # 腦後的結
            for sg in (1, -1):
                pts = [Vector((sg * 0.004, HY + 0.122, 1.660)), Vector((sg * 0.011, HY + 0.133, 1.630)), Vector((sg * 0.015, HY + 0.134, 1.590)),
                       Vector((sg * 0.017, HY + 0.126, 1.548)), Vector((sg * 0.020, HY + 0.118 + 0.006 * sg, 1.512))]
                ribbon(P, [HM @ q for q in pts], [HM.to_3x3().normalized() @ Vector((0.25 * sg, 1, 0.2)).normalized()] * 5, 0.022, 0.003, band)


def band_(P, HM, HY, z0, z1, rx, ry, mat_name):
    band(P, (0, HY), z0, z1, rx, ry, mat_name, M=HM, seg=14)


def bow(P, M, length=1.26, mat_wood='wood', mat_grip='leather_dark', mat_string='string'):
    """反曲弓 (上了弦): 區域 z = 弓的上端, 區域 +y = 弦的一側 (朝向射手), 握把在原點"""
    h = length / 2
    prof = [(0.00, 0.000), (0.12, 0.004), (0.32, 0.045), (0.55, 0.105), (0.76, 0.150), (0.90, 0.158), (1.00, 0.128)]   # (沿弓臂的比例, 往弦側的偏移)
    for sg in (1, -1):
        pts, rad = [], []
        for i in range(25):
            t = i / 24
            y = lerp_tab([(a, b, 0) for a, b in prof], t)[0]
            pts.append(Vector((0, y, sg * h * t)))
            w = 0.016 - 0.007 * t
            rad.append((0.0105 - 0.005 * t if t < 0.9 else 0.006, w))                                # 扁平的弓臂: 厚 x 寬
        tube(P, pts, rad, mat_wood, seg=8, up=(1, 0, 0), M=M)
        tube(P, [pts[-1] + Vector((0, -0.012, sg * 0.012)), pts[-1], pts[-1] + Vector((0, 0.004, sg * 0.016))], 0.0050, 'bronze', seg=6, M=M)   # 弓弭 (掛弦的弓梢)
    loft(P, [(0, 0, -0.065, 0.0135, 0.0175), (0, 0.001, 0.0, 0.0150, 0.0185), (0, 0, 0.065, 0.0135, 0.0175)], mat_grip, seg=12, M=M)   # 弓弣 (握把纏皮)
    for z in (-0.075, 0.075):
        band(P, (0, 0), z - 0.006, z + 0.006, 0.0145, 0.0185, 'bronze', M=M, seg=12)
    ytip = prof[-1][1]
    tube(P, [Vector((0, ytip, -h)), Vector((0, ytip, 0)), Vector((0, ytip, h))], 0.0016, mat_string, seg=5, M=M)   # 弦
    loft(P, [(0, ytip, -0.035, 0.0026, 0.0026), (0, ytip, 0.035, 0.0026, 0.0026)], mat_string, seg=6, M=M)          # 弦中段的纏線


def pose_drive():
    """御車: 兩前臂前伸, 雙手握轡繩於腹前"""
    p = base_stance(5, 8)
    for s in (1, -1):
        arm_pose(p, s, (s * 0.20, -0.20, -1.0), (-s * 0.16, -1.0, 0.16), (0, -0.25, 1.0))
    p['spine'] = Rx(-4)
    return p


def drive_hands():
    """御車姿勢下左右手握點的世界座標 (站立點在原點): 戰車的轡繩接到這裡"""
    M = fk(pose_drive())
    return M['hand.L'] @ G_L, M['hand.R'] @ G_R


def pose_bow(aim=False):
    """持弓: 左手握弓。aim=False 提弓垂在身側, aim=True 左臂前伸舉弓、右手搭弦"""
    p = base_stance(5, 8)
    if aim:
        arm_pose(p, 1, (0.30, -1.0, 0.02), (0.05, -1.0, 0.04), (0, 0, 1))
        arm_pose(p, -1, (-0.55, -0.55, -0.60), (0.70, -0.72, 0.42), (0, 0, 1))
        p['chest'] = Rz(-10)
    else:
        arm_pose(p, 1, (0.20, -0.02, -1.0), (0.14, -0.30, -1.0), (0.12, -0.42, 1.0))
        arm_pose(p, -1, (-0.17, 0.02, -1.0), (-0.11, -0.12, -1.0), (0, -1, -0.12))
    return p


BOW_GRIP = T(G_L) @ Rx(90, 4) @ Rz(90, 4)       # 弓掛在 prop.L: 弓身沿握把方向, 弦在手肘那一側


def roll_prop(p, bone, rest_axis, target):
    """把手上的東西繞握把軸轉, 讓它原本朝 rest_axis 的那一面盡量朝向 target (世界方向)"""
    M = fk(p)[bone].to_3x3()
    z = (M @ Vector((0, -1, 0))).normalized()
    a = M @ Vector(rest_axis)
    a = (a - z * a.dot(z)).normalized()
    t = Vector(target)
    t = (t - z * t.dot(z)).normalized()
    p_world(p, bone, Matrix.Rotation(math.atan2(z.dot(a.cross(t)), a.dot(t)), 3, z))
    return p


def crossbow(P, MC, SR=GRIP_R - 0.001, bolt=True):
    """弩: 區域 z = 前, 區域 y = 弩臂上方, 區域 x = 弓展方向; 握點在原點"""
    loft(P, [(0, 0, -0.130, 0.010, 0.012), (0, 0, -0.122, 0.018, 0.021), (0, 0, -0.100, 0.0195, 0.022), (0, 0, -0.045, SR, SR + 0.0005),
             (0, 0, 0.045, SR, SR + 0.0005), (0, 0.004, 0.080, 0.018, 0.024), (0, 0.006, 0.50, 0.017, 0.023), (0, 0.006, 0.515, 0.011, 0.016)],
         'wood', seg=20, M=MC, n=2.6)                                                                    # 弩臂
    box(P, (0, 0.036, 0.110), (0.022, 0.018, 0.064), 'bronze', M=MC)                                     # 弩機 (郭)
    box(P, (0, 0.054, 0.090), (0.007, 0.034, 0.010), 'bronze', M=MC, taper=0.7)                          # 望山
    box(P, (0, 0.049, 0.124), (0.012, 0.014, 0.012), 'bronze', M=MC)                                     # 牙
    box(P, (0, 0, 0), (0.007, 0.044, 0.011), 'bronze', M=MC @ T(0, -0.034, 0.088) @ Rx(-22, 4), taper=0.7)   # 懸刀 (扳機)
    BZ, HALF, SWEEP = 0.43, 0.37, 0.14
    bow_pts, bow_r = [], []
    for i in range(-20, 21):
        f = i / 20
        bow_pts.append((HALF * f, 0.006, BZ - SWEEP * abs(f) ** 1.7 + 0.035 * max(0, abs(f) - 0.8) / 0.2))
        bow_r.append((0.016 - 0.008 * abs(f), 0.010 - 0.005 * abs(f)))
    tube(P, bow_pts, bow_r, 'wood_dark', seg=10, up=(0, 1, 0), M=MC)                                     # 弓
    for f in (-0.96, -0.5, 0.5, 0.96):                                                                   # 弓上纏繩
        i0 = int(round(f * 20)) + 20
        for k in range(-2, 3):
            i = max(1, min(39, i0 + k))
            a, b = Vector(bow_pts[i]), Vector(bow_pts[i + 1])
            r = bow_r[i]
            tube(P, [a, b], [(r[0] + 0.0015, r[1] + 0.0015)] * 2, 'leather_dark', seg=10, up=(0, 1, 0), M=MC)
    band(P, (0, 0.006), BZ - 0.035, BZ + 0.035, 0.0205, 0.0265, 'leather_dark', M=MC, seg=20, n=2.6)     # 縛弓
    tipz = bow_pts[0][2]
    tube(P, [(-HALF, 0.006, tipz), (0, 0.031, tipz + 0.012), (HALF, 0.006, tipz)], 0.0022, 'string', seg=6, M=MC)   # 弦
    tube(P, [(-0.026, 0.004, 0.505), (-0.040, 0.004, 0.530), (-0.040, 0.004, 0.575), (-0.028, 0.004, 0.600), (0.028, 0.004, 0.600),
             (0.040, 0.004, 0.575), (0.040, 0.004, 0.530), (0.026, 0.004, 0.505)], 0.0058, 'patina', seg=8, up=(0, 1, 0), M=MC)   # 前端銅環
    if bolt:
        loft(P, [(0, 0.034, 0.13, 0.0038, 0.0038), (0, 0.034, 0.50, 0.0038, 0.0038)], 'wood', seg=6, M=MC)   # 弩矢
        loft(P, [(0, 0.034, 0.50, 0.006, 0.006), (0, 0.034, 0.555, 0.001, 0.001)], 'bronze', seg=6, M=MC, n=1.0, smooth=False)


SCALP = [(-90, 0.080), (-62, 0.076), (-42, 0.052), (-22, 0.026), (-6, 0.020), (14, 0.014), (34, -0.030), (60, -0.066), (90, -0.082)]   # 髮際線 (頭部區域座標): 方位角 (-90 正前, 0 正側, 90 正後) -> 高度


def hair_fitted(P, band=None, tails=True, pin=False, thick=0.0058):
    """束髮: 直接由頭型往外長一層頭髮 (貼合三張臉共用的顱形), 往頭頂梳成髮髻。
    band = 頭巾材質 (None 不戴); tails = 頭巾在腦後打結垂下兩條帶尾; pin = 橫貫髮髻的髮笄"""
    hd = load('scalp')                          # 固定的顱形; 不跟著某張臉走, 改臉時髮髻的網格和貼圖才不會變
    V, F = hd['v'].astype(np.float64), hd['f']
    hc = np.array(HC)
    L = (V - hc) / HEAD_S
    ang = np.degrees(np.arctan2(L[:, 1], np.abs(L[:, 0])))
    line = np.interp(ang, [a for a, _ in SCALP], [z for _, z in SCALP])
    h = L[:, 2] - line                                                   # 高出髮際線多少
    fn = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]])
    N = np.zeros_like(V)
    for k in range(3):
        np.add.at(N, F[:, k], fn)
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
    phi = np.arctan2(L[:, 1] - 0.015, L[:, 0])
    t = thick * np.clip(h / 0.022, 0, 1) ** 0.7 + 0.0010
    t = t * (1 + 0.16 * np.sin(phi * 44 + 2.5 * np.sin(L[:, 2] * 55))) + 0.0035 * np.clip((L[:, 2] - 0.075) / 0.045, 0, 1)
    sel = h > -0.003
    fs = F[sel[F].all(axis=1)]
    idx = np.full(len(V), -1)
    used = np.unique(fs)
    idx[used] = np.arange(len(used))
    add_mesh(P, {'v': (V + N * t[:, None])[used], 'f': idx[fs]}, 'hair', col=False)
    top = float(V[:, 2].max())
    HMB = T(0, 0.010 * HEAD_S, top + 0.003 - 1.737) @ T(0, 0, 0) @ Matrix.Identity(4)   # 髮髻: 設計座標 z = 1.737 對到頭頂
    loft(P, [(0, 0, 1.730, 0.027, 0.029), (0, 0, 1.762, 0.021, 0.023)], 'hair', seg=14, M=HMB)
    band_(P, HMB, 0, 1.751, 1.761, 0.0235, 0.0255, 'wrap')                                           # 束髮的布條
    BUN = Vector((0, 0.004, 1.781))
    sphere(P, BUN, 0.029, 'hair', seg=16, rings=9, scale=(1.0, 1.08, 0.80), M=HMB)
    for k, (ax, ay, rr) in enumerate(((0, 0, 0.025), (38, 0, 0.023), (-38, 0, 0.023), (0, 40, 0.022), (0, -40, 0.022))):   # 盤繞的髮束
        MBun = HMB @ T(BUN + Vector((0, 0, 0.002))) @ Rx(ax, 4) @ Ry(ay, 4)
        tube(P, [(rr * cos(a), rr * 1.06 * sin(a), 0.004 * sin(3 * a + k)) for a in [2 * pi * j / 16 for j in range(16)]],
             [(0.0072, 0.0082)] * 16, 'hair', seg=6, closed=True, M=MBun)
    if pin:
        tube(P, [(-0.060, 0.004, 1.783), (-0.03, 0.004, 1.784), (0.03, 0.004, 1.784), (0.064, 0.004, 1.783)],
             [0.0022, 0.0034, 0.0034, 0.0026], 'wood_dark', seg=6, M=HMB)
    if band:                                                                                         # 頭巾: 前高後低地繞頭一圈
        CY = 0.008
        az = np.degrees(np.arctan2(L[:, 1] - CY, L[:, 0]))
        rad = np.hypot(L[:, 0], L[:, 1] - CY)
        W = 0.036

        def zc(a_deg):
            return 0.057 - 0.014 * sin(radians(a_deg))                     # a = -90 正前: 0.062; 90 正後: 0.038

        tab = []
        for i in range(73):
            a = -180 + 5 * i
            da = np.abs((az - a + 180) % 360 - 180)
            row = []
            for dz in (-W / 2, 0.0, W / 2):
                m = (da < 7) & (np.abs(L[:, 2] - zc(a) - dz) < 0.010)
                row.append(float(rad[m].max()) if m.any() else 0.08)
            tab.append(row)

        def S_band(u, v):
            a = -180 + 360 * u
            i = min(71, int((a + 180) / 5))
            f = (a + 180) / 5 - i
            r3 = [tab[i][k] * (1 - f) + tab[i + 1][k] * f for k in range(3)]
            w = v * 2
            r = (r3[0] * (1 - w) + r3[1] * w) if w <= 1 else (r3[1] * (2 - w) + r3[2] * (w - 1))
            r += thick + 0.0030 + 0.0006 * sin(a * 0.3 + v * 9)
            return HC + Vector((r * cos(radians(a)), CY + r * sin(radians(a)), zc(a) + (v - 0.5) * W)) * HEAD_S
        sheet(P, S_band, 60, 4, band, closed_u=True, thick=0.0028)
        if tails:
            kb = S_band(0.75, 0.5)                                         # 正後方
            sphere(P, kb + Vector((0, 0.006, 0)), 0.013, band, seg=10, rings=6, scale=(1.35, 0.8, 1.0))
            for sg in (1, -1):
                pts = [kb + Vector((sg * 0.004, 0.008, -0.004)), kb + Vector((sg * 0.012, 0.016, -0.035)), kb + Vector((sg * 0.016, 0.012, -0.075)),
                       kb + Vector((sg * 0.019, 0.000, -0.115)), kb + Vector((sg * 0.023, -0.010 + 0.006 * sg, -0.150))]
                ribbon(P, pts, [Vector((0.25 * sg, 1, 0.2)).normalized()] * 5, 0.022, 0.003, band)
    return HMB
