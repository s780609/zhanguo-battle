"""魏武卒試作：用程式在 Blender 裡建模、綁骨架、做動作，匯出 glb。丟棄式試作。
角色面向 -Y，Z 向上，左手在 +X。單位公尺。"""
import bpy, bmesh, math, os, sys, random
random.seed(4)
import numpy as np
from mathutils import Vector, Matrix, Quaternion
from PIL import Image, ImageDraw

OUT = os.path.dirname(os.path.abspath(__file__)); REF = '/tmp/claude-0/-home-user/4cd353f6-b533-507b-9945-8356fe1b5470/images/1.jpg'
V = Vector
X, Y, Z = V((1, 0, 0)), V((0, 1, 0)), V((0, 0, 1))
rad = math.radians
clamp = lambda v, a=0., b=1.: max(a, min(b, v))
def smooth(a, b, v):
    t = clamp((v - a) / (b - a)); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- 骨架關節
J = dict(
    hips=V((0, 0, .95)), spine=V((0, 0, 1.08)), chest=V((0, 0, 1.28)), neck=V((0, 0, 1.48)), head=V((0, 0, 1.56)), top=V((0, 0, 1.76)),
)
for s, k in ((1, 'L'), (-1, 'R')):
    J['sho' + k] = V((s * .20, 0, 1.43)); J['elb' + k] = V((s * .245, .01, 1.15)); J['wri' + k] = V((s * .265, -.02, .90)); J['han' + k] = V((s * .27, -.03, .80))
    J['hip' + k] = V((s * .095, 0, .93)); J['kne' + k] = V((s * .10, -.012, .50)); J['ank' + k] = V((s * .10, .012, .085)); J['toe' + k] = V((s * .10, -.15, .02))
BONES = [  # 名稱, 頭, 尾, 父
    ('hips', 'hips', 'spine', None), ('spine', 'spine', 'chest', 'hips'), ('chest', 'chest', 'neck', 'spine'), ('neck', 'neck', 'head', 'chest'), ('head', 'head', 'top', 'neck'),
]
for k in 'LR':
    BONES += [('upperarm.' + k, 'sho' + k, 'elb' + k, 'chest'), ('forearm.' + k, 'elb' + k, 'wri' + k, 'upperarm.' + k), ('hand.' + k, 'wri' + k, 'han' + k, 'forearm.' + k),
              ('thigh.' + k, 'hip' + k, 'kne' + k, 'hips'), ('shin.' + k, 'kne' + k, 'ank' + k, 'thigh.' + k), ('foot.' + k, 'ank' + k, 'toe' + k, 'shin.' + k)]

# ---------------------------------------------------------------- 網格累加器
class MB:
    def __init__(s): s.v = []; s.col = []; s.w = []; s.f = []; s.fm = []; s.fs = []; s.fuv = []; s.mats = []
    def mat(s, name):
        if name not in s.mats: s.mats.append(name)
        return s.mats.index(name)
    def vert(s, p, w, col=(1, 1, 1)):
        p = V(p); s.col.append(col); s.v.append(p); s.w.append(w(p) if callable(w) else w); return len(s.v) - 1
    def face(s, idx, mat, smooth=True, uv=None):
        s.f.append(tuple(idx)); s.fm.append(s.mat(mat)); s.fs.append(smooth); s.fuv.append(uv)
M = MB()

def frame(n):
    n = n.normalized(); u = X - n * X.dot(n)
    if u.length < 1e-4: u = Y - n * Y.dot(n)
    u.normalize(); return n, u, n.cross(u)

def loft(rings, mat, seg=14, smooth_=True, tile=.06, caps=True, col=None):
    """rings: [dict(c, rx, ry, w, n?, ryf?, ryb?)] 沿路徑放樣的管子"""
    idx = []; L = 0
    for i, r in enumerate(rings):
        c = V(r['c'])
        if 'n' in r: n = V(r['n'])
        else: n = V(rings[min(i + 1, len(rings) - 1)]['c']) - V(rings[max(i - 1, 0)]['c'])
        n, u, v = frame(n)
        if i: L += (c - V(rings[i - 1]['c'])).length
        row = []
        for j in range(seg):
            a = j / seg * math.tau; sv = math.sin(a); ry = r['ry']
            if 'ryf' in r: ry = r['ryf'] if (v * sv).y < 0 else r.get('ryb', r['ry'])
            p_ = c + u * r['rx'] * math.cos(a) + v * ry * sv; row.append(M.vert(p_, r['w'], col(p_) if col else (1, 1, 1)))
        idx.append((row, L, (r['rx'] + r['ry']) * math.pi))
    for i in range(len(idx) - 1):
        (a, la, ca), (b, lb, cb) = idx[i], idx[i + 1]
        for j in range(seg):
            k = (j + 1) % seg; u0, u1 = j / seg, (j + 1) / seg
            M.face((a[j], a[k], b[k], b[j]), mat, smooth_, [(u0 * ca / tile, la / tile), (u1 * ca / tile, la / tile), (u1 * cb / tile, lb / tile), (u0 * cb / tile, lb / tile)])
    if caps:
        for row, r in ((idx[0][0], rings[0]), (idx[-1][0], rings[-1])):
            c = M.vert(sum((M.v[i] for i in row), V()) / seg, r['w'])
            for j in range(seg): M.face((row[j], row[(j + 1) % seg], c), mat, smooth_)

def ellipsoid(c, r, mat, w, rot=None, seg=12, rings=8, deform=None, smooth_=True, color=None, uvfn=None):
    c = V(c); grid = []; UV = {}
    for i in range(rings + 1):
        th = math.pi * i / rings; row = []
        for j in range(seg):
            ph = math.tau * j / seg; d = V((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), math.cos(th)))
            p = deform(d) if deform else V((d.x * r[0], d.y * r[1], d.z * r[2]))
            if rot: p = rot @ p
            row.append(M.vert(c + p, w, color(d) if color else (1, 1, 1)))
            if uvfn: UV[row[-1]] = uvfn(c + p, d)
            if i in (0, rings): row = row * seg; break
        grid.append(row)
    for i in range(rings):
        for j in range(seg):
            k = (j + 1) % seg; q = [grid[i][j], grid[i + 1][j], grid[i + 1][k], grid[i][k]]
            q = [x for n_, x in enumerate(q) if x not in q[:n_]]
            if len(q) >= 3: M.face(q, mat, smooth_, [UV[x] for x in q] if uvfn else None)

def box(c, size, mat, w, rot=None, smooth_=False):
    c = V(c); ids = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                p = V((sx * size[0] / 2, sy * size[1] / 2, sz * size[2] / 2)); ids.append(M.vert(c + (rot @ p if rot else p), w))
    for q in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)): M.face([ids[i] for i in q], mat, smooth_)

def plate(c, n, up, wb, wt, h, t, mat, w, lift=.004, bevel=.005, stitch=None):
    """一片甲片：背面梯形、正面內縮，像倒角的小牌子"""
    c = V(c); n = V(n).normalized(); up = (V(up) - n * V(up).dot(n)).normalized(); r = up.cross(n)
    ids = []; k = random.uniform(.62, 1.08); col = (k, k * random.uniform(.9, 1.), k * random.uniform(.86, 1.))
    for off, b in ((0, 0), (t, bevel)):
        for sy, wd in ((-1, wb), (1, wt)):
            for sx in (-1, 1):
                ids.append(M.vert(c + r * sx * (wd / 2 - b) + up * sy * (h / 2 - b) + n * (off + (lift if sy < 0 else 0)), w, col))
    for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)): M.face([ids[i] for i in q], mat, False)
    if stitch:
        R = Matrix((r, n, up)).transposed()
        for sx in (-.22, .22): box(c + r * sx * wb + up * h * .12 + n * (t + lift * .4 + .001), (wb * .1, .004, h * .42), stitch, w, R)

def prism(poly, x0, x1, mat, w, tf=None):
    """YZ 平面上的多邊形沿 X 拉出厚度"""
    a = [M.vert((tf @ V((x0, y, z))) if tf else V((x0, y, z)), w) for y, z in poly]; b = [M.vert((tf @ V((x1, y, z))) if tf else V((x1, y, z)), w) for y, z in poly]
    M.face(a, mat, False); M.face(b[::-1], mat, False)
    for i in range(len(poly)):
        k = (i + 1) % len(poly); M.face((a[i], b[i], b[k], a[k]), mat, False)

# ---------------------------------------------------------------- 權重
def w_torso(p):
    z = p.z
    if z < 1.0: return w_skirt(p)
    if z < 1.14: t = smooth(1.0, 1.14, z); return {'hips': 1 - t, 'spine': t}
    if z < 1.36: t = smooth(1.16, 1.36, z); return {'spine': 1 - t, 'chest': t}
    return {'chest': 1}
def w_skirt(p):
    k = clamp((1.0 - p.z) / .42) * .8; l = clamp(.5 + p.x / .14)
    return {'hips': 1 - k, 'thigh.L': k * l, 'thigh.R': k * (1 - l)}
def torso_r(z):
    pts = [(.55, .20, .16), (.98, .165, .118), (1.08, .150, .108), (1.30, .176, .122), (1.40, .172, .108), (1.45, .165, .09)]
    for (z0, a0, b0), (z1, a1, b1) in zip(pts, pts[1:]):
        if z <= z1: t = clamp((z - z0) / (z1 - z0)); return a0 + (a1 - a0) * t, b0 + (b1 - b0) * t
    return pts[-1][1:]

# ---------------------------------------------------------------- 身體與衣服
def body():
    # 深衣（紅）：肩到膝上的下襬
    rings = []
    for z in (1.475, 1.455, 1.42, 1.36, 1.30, 1.20, 1.08, .98, .88, .76, .64, .56):
        a, b = torso_r(z)
        if z > 1.46: a, b = .07, .07
        if z < .98: t = (.98 - z) / .42; a, b = .168 + .06 * t, .12 + .065 * t
        rings.append(dict(c=(0, .005, z), rx=a + .006, ry=b + .006, w=w_torso, n=(0, 0, -1)))
    def dirt(p): k = 1 - .38 * smooth(.8, .56, p.z) - .12 * smooth(1.2, 1.45, p.z); return (k, k * .97, k * .9)
    loft(rings, 'robe', seg=20, col=dirt)
    # 交領
    loft([dict(c=(0, .0, 1.475), rx=.074, ry=.074, w={'chest': 1}, n=(0, .25, 1)), dict(c=(0, -.005, 1.5), rx=.062, ry=.064, w={'chest': .5, 'neck': .5}, n=(0, .25, 1))], 'collar', seg=14)
    # 脖子
    loft([dict(c=(0, .012, 1.46), rx=.056, ry=.058, w={'chest': 1}), dict(c=(0, .008, 1.52), rx=.05, ry=.052, w={'neck': 1}), dict(c=(0, .004, 1.58), rx=.05, ry=.054, w={'head': 1})], 'skin', seg=12)
    for s, k in ((1, 'L'), (-1, 'R')):
        hip, kne, ank = J['hip' + k], J['kne' + k], J['ank' + k]; T, S, F = 'thigh.' + k, 'shin.' + k, 'foot.' + k
        # 褲管
        loft([dict(c=hip + V((0, 0, .04)), rx=.088, ry=.095, w={'hips': .6, T: .4}), dict(c=hip.lerp(kne, .3), rx=.083, ry=.09, w={T: 1}), dict(c=hip.lerp(kne, .7), rx=.07, ry=.075, w={T: 1}),
              dict(c=kne + V((0, 0, .03)), rx=.062, ry=.066, w={T: .7, S: .3}), dict(c=kne + V((0, 0, -.04)), rx=.06, ry=.062, w={T: .3, S: .7}), dict(c=kne.lerp(ank, .22), rx=.062, ry=.066, w={S: 1})], 'trousers')
        # 綁腿（行纏）
        rings = []
        for i in range(9):
            t = .2 + .7 * i / 8; bulge = .058 * (1 - .32 * smooth(.35, 1, t))
            rings.append(dict(c=kne.lerp(ank, t) + V((0, .01 * math.sin(t * 3), 0)), rx=bulge * .95, ry=bulge * 1.05, w={S: 1} if t < .8 else {S: .6, F: .4}))
        loft(rings, 'puttee', col=lambda p: (lambda k: (k, k * .96, k * .9))(.6 + .4 * smooth(.08, .4, p.z)))
        # 布履
        a = ank; sole = lambda y, z: V((a.x, a.y + y, z))
        loft([dict(c=sole(.065, .045), rx=.03, ry=.03, w={F: 1}, n=(0, -1, 0)), dict(c=sole(.045, .05), rx=.042, ry=.048, w={F: 1}, n=(0, -1, 0)), dict(c=sole(-.02, .052), rx=.047, ry=.05, w={F: 1}, n=(0, -1, 0)),
              dict(c=sole(-.09, .04), rx=.05, ry=.036, w={F: 1}, n=(0, -1, 0)), dict(c=sole(-.15, .032), rx=.047, ry=.028, w={F: 1}, n=(0, -1, 0)), dict(c=sole(-.185, .035), rx=.03, ry=.026, w={F: 1}, n=(0, -1, 0))], 'shoe', seg=12)
        box(sole(-.06, .008), (.098, .25, .016), 'sole', {F: 1})
        # 袖子
        sho, elb, wri = J['sho' + k], J['elb' + k], J['wri' + k]; U, A, H = 'upperarm.' + k, 'forearm.' + k, 'hand.' + k
        loft([dict(c=sho + V((-s * .03, 0, .01)), rx=.06, ry=.07, w={'chest': .7, U: .3}), dict(c=sho.lerp(elb, .12), rx=.066, ry=.07, w={'chest': .3, U: .7}), dict(c=sho.lerp(elb, .5), rx=.062, ry=.064, w={U: 1}),
              dict(c=sho.lerp(elb, .9), rx=.056, ry=.058, w={U: .75, A: .25}), dict(c=elb.lerp(wri, .1), rx=.055, ry=.057, w={U: .25, A: .75}), dict(c=elb.lerp(wri, .3), rx=.054, ry=.056, w={A: 1})], 'robe')
        # 皮護臂
        loft([dict(c=elb.lerp(wri, .22), rx=.052, ry=.054, w={A: 1}), dict(c=elb.lerp(wri, .3), rx=.056, ry=.058, w={A: 1}), dict(c=elb.lerp(wri, .6), rx=.05, ry=.05, w={A: 1}), dict(c=elb.lerp(wri, .93), rx=.041, ry=.04, w={A: 1}), dict(c=elb.lerp(wri, .96), rx=.036, ry=.034, w={A: 1})], 'leather')
        for t in (.34, .62, .9): loft([dict(c=elb.lerp(wri, t - .012), rx=.057 - .017 * t, ry=.058 - .018 * t, w={A: 1}), dict(c=elb.lerp(wri, t + .012), rx=.056 - .017 * t, ry=.057 - .018 * t, w={A: 1})], 'lace', caps=False, seg=12)
        # 手：握拳，握柄沿 Y
        hc = V((s * .27, -.03, .825)); wH = {H: 1}
        loft([dict(c=wri.lerp(hc, -.1), rx=.033, ry=.028, w={A: .5, H: .5}), dict(c=wri.lerp(hc, .45), rx=.036, ry=.026, w=wH), dict(c=hc + V((0, 0, .02)), rx=.04, ry=.03, w=wH)], 'skin', seg=10)
        ellipsoid(hc, (.036, .044, .04), 'skin', wH, seg=10, rings=6)
        for i in range(4): ellipsoid(hc + V((s * .026, -.033 + i * .022, -.012)), (.016, .0115, .03), 'skin', wH, seg=6, rings=4)
        ellipsoid(hc + V((-s * .028, -.03, .004)), (.014, .03, .014), 'skin', wH, seg=6, rings=4, rot=Matrix.Rotation(rad(20 * s), 3, 'Z'))

def head():
    C = V((0, -.002, 1.638)); RX, RY, RZ = .078, .095, .116; w = {'head': 1}
    def surf(d):
        p = V((d.x * RX, d.y * RY, d.z * RZ)); fx, fz, fr = d.x, d.z, max(0., -d.y)
        if fz < -.1:
            t = smooth(.1, 1.0, -fz); p.x *= 1 - .27 * t - .1 * smooth(.6, 1, -fz)
            if d.y > 0: p.y *= 1 - .3 * t
            else: p.y *= 1 - .08 * t
        gate = smooth(.25, .7, fr)
        g = lambda cx, cz, sx, sz: math.exp(-((fx - cx) / sx) ** 2 - ((fz - cz) / sz) ** 2) * gate
        p.y -= .0075 * g(0, .17, .6, .06)                                   # 眉骨
        p.y += .011 * (g(.34, .04, .15, .07) + g(-.34, .04, .15, .07))   # 眼窩
        p.y -= .011 * g(0, -.02, .085, .2) + .024 * g(0, -.19, .11, .075) + .007 * (g(.13, -.21, .07, .05) + g(-.13, -.21, .07, .05))         # 鼻樑、鼻頭
        p.y += .004 * g(0, -.27, .3, .035)                                    # 人中
        p.y -= .006 * (g(.48, -.12, .2, .15) + g(-.48, -.12, .2, .15)); p.y += .004 * (g(.3, -.32, .12, .12) + g(-.3, -.32, .12, .12))        # 顴骨
        p.y -= .008 * g(0, -.42, .26, .065); p.y += .005 * g(0, -.42, .24, .014)   # 嘴唇、唇縫
        p.y -= .011 * g(0, -.74, .24, .12)                                    # 下巴
        return p
    def tint(d):
        fx, fz, fr = d.x, d.z, smooth(.2, .7, max(0., -d.y)); g = lambda cx, cz, sx, sz: math.exp(-((fx - cx) / sx) ** 2 - ((fz - cz) / sz) ** 2) * fr
        c = V((1, 1, 1)); mix = lambda col, k: c.lerp(V(col), clamp(k))
        c = mix((.74, .66, .62), .9 * (g(.34, .05, .16, .07) + g(-.34, .05, .16, .07)))       # 眼窩
        c = mix((1., .82, .78), .7 * (g(.46, -.15, .2, .14) + g(-.46, -.15, .2, .14) + g(0, -.19, .1, .07)))   # 顴、鼻頭泛紅
        c = mix((.80, .52, .48), 1.1 * g(0, -.42, .2, .045))                                    # 唇
        c = mix((.62, .56, .54), g(0, -.42, .2, .01))                                           # 唇縫
        c = mix((.80, .78, .78), .55 * fr * smooth(.25, .6, -fz))                                # 鬍青
        return tuple(c)
    def uv(p, d):
        u = (271.5 + p.x * 365 - 248) / 48; v = 1 - (173 + (1.643 - p.z) * 410 - 160) / 60; t = smooth(-.5, -.15, d.y)
        return (clamp(u + (1 if p.x > 0 else -1) * t, .02, .98), clamp(v, .02, .98))
    ellipsoid(C, None, 'face', w, seg=84, rings=52, deform=surf, uvfn=uv)
    for s in (1, -1): ellipsoid(C + V((s * .077, .012, .0)), (.008, .017, .027), 'skin', w, seg=8, rings=5)
    return C

def helmet(C):
    """鐵札冑：甲片一圈圈疊成的圓頂，後面垂下護頸，露出臉"""
    w = {'head': 1}; z0 = C.z + .036; R = (.094, .109, .098); c0 = V((0, .006, z0))
    ellipsoid(c0, None, 'iron_dark', w, seg=20, rings=12, deform=lambda d: V((d.x * (R[0] - .004), d.y * (R[1] - .004), max(-.004, d.z * (R[2] - .004)))))
    P = lambda a, e, k=0.: c0 + V(((R[0] + k) * math.cos(e) * math.cos(a), (R[1] + k) * math.cos(e) * math.sin(a), (R[2] + k) * math.sin(e)))
    rows = [(8, 20), (27, 18), (46, 15), (64, 11)]
    for ri, (el, n) in enumerate(rows):
        e = rad(el); de = rad(11.5)
        for i in range(n):
            a = (i + .5 * (ri % 2)) / n * math.tau; c = P(a, e, .002 + ri * .0025)
            nrm = V((math.cos(e) * math.cos(a) / R[0], math.cos(e) * math.sin(a) / R[1], math.sin(e) / R[2])); up = P(a, e + .05) - P(a, e - .05)
            wb = (P(a + math.pi / n, e - de) - P(a - math.pi / n, e - de)).length * 1.12; wt = (P(a + math.pi / n, e + de) - P(a - math.pi / n, e + de)).length * 1.12
            plate(c, nrm, up, wb, wt, (P(a, e + de) - P(a, e - de)).length * 1.18, .004, 'iron', w, lift=.003, bevel=.004)
    # 頂蓋與纓
    loft([dict(c=c0 + V((0, 0, R[2] * .955)), rx=.04, ry=.045, w=w), dict(c=c0 + V((0, 0, R[2] + .008)), rx=.032, ry=.036, w=w), dict(c=c0 + V((0, 0, R[2] + .014)), rx=.012, ry=.012, w=w),
          dict(c=c0 + V((0, 0, R[2] + .04)), rx=.008, ry=.008, w=w)], 'bronze', seg=12)
    loft([dict(c=c0 + V((0, 0, R[2] + .038)), rx=.008, ry=.008, w=w), dict(c=c0 + V((0, .006, R[2] + .075)), rx=.026, ry=.026, w=w), dict(c=c0 + V((0, .03, R[2] + .1)), rx=.03, ry=.02, w=w),
          dict(c=c0 + V((0, .07, R[2] + .075)), rx=.022, ry=.016, w=w), dict(c=c0 + V((0, .1, R[2] + .02)), rx=.006, ry=.006, w=w)], 'tassel', seg=8)
    # 額帶
    loft([dict(c=c0 + V((0, 0, -.006)), rx=R[0] + .004, ry=R[1] + .004, w=w, n=(0, 0, 1)), dict(c=c0 + V((0, 0, .012)), rx=R[0] + .005, ry=R[1] + .005, w=w, n=(0, 0, 1))], 'bronze', seg=24)
    # 護頸三排：只圍後面和兩側
    for ri in range(3):
        z = z0 - .03 - ri * .042; n = 13 + ri; a0, a1 = rad(-38 - ri * 4), rad(218 + ri * 4); rx, ry = R[0] + .003 + ri * .005, R[1] + .003 + ri * .007
        for i in range(n):
            a = a0 + (a1 - a0) * (i + .5) / n; c = V((rx * math.cos(a), .006 + ry * math.sin(a), z)); nrm = V((ry * math.cos(a), rx * math.sin(a), 0)).normalized() + V((0, 0, -.14))
            wd = math.hypot(rx * math.sin(a), ry * math.cos(a)) * (a1 - a0) / n * 1.12
            plate(c, nrm, Z, wd, wd, .05, .004, 'iron', w, lift=.004, bevel=.004)
    # 頤下繫帶
    loft([dict(c=(.083, -.012, z0 - .02), rx=.006, ry=.003, w=w), dict(c=(.068, -.05, 1.555), rx=.006, ry=.003, w=w), dict(c=(.0, -.084, 1.523), rx=.006, ry=.003, w=w),
          dict(c=(-.068, -.05, 1.555), rx=.006, ry=.003, w=w), dict(c=(-.083, -.012, z0 - .02), rx=.006, ry=.003, w=w)], 'lace', seg=6)

def armor():
    """髹漆皮甲：身甲七排、甲裙四排、披膊四排，紅絲繩綴連"""
    def ring(z, n, h, rx, ry, w, skip=lambda a, p: False, stagger=0, mat='lacquer'):
        for i in range(n):
            a = (i + stagger) / n * math.tau; p = V((rx * math.cos(a), .005 + ry * math.sin(a), z))
            if skip(a, p): continue
            wd = math.hypot(rx * math.sin(a), ry * math.cos(a)) * math.tau / n * 1.1
            plate(p, (ry * math.cos(a), rx * math.sin(a), 0), Z, wd, wd, h, .005, mat, w, lift=.005, stitch='stitch')
    for i in range(9):
        z = 1.41 - i * .039; a, b = torso_r(z); ring(z, 26, .047, a + .016, b + .016, w_torso, skip=lambda a_, p, z=z: z > 1.33 and abs(p.x) > .135, stagger=.5 * (i % 2))
    # 肩帶與胸口上緣
    for s in (1, -1):
        loft([dict(c=(s * .11, -.105, 1.415), rx=.03, ry=.007, w={'chest': 1}, n=(0, .2, 1)), dict(c=(s * .115, -.07, 1.468), rx=.032, ry=.007, w={'chest': 1}, n=(0, 1, .6)), dict(c=(s * .12, .005, 1.492), rx=.034, ry=.007, w={'chest': 1}, n=(0, 1, 0)),
              dict(c=(s * .115, .08, 1.468), rx=.032, ry=.007, w={'chest': 1}, n=(0, 1, -.6)), dict(c=(s * .11, .115, 1.415), rx=.03, ry=.007, w={'chest': 1}, n=(0, .2, -1))], 'lacquer', seg=8)
    # 腰帶與帶鉤
    a, b = torso_r(1.075)
    loft([dict(c=(0, .005, 1.03), rx=a + .027, ry=b + .027, w=w_torso, n=(0, 0, 1)), dict(c=(0, .005, 1.075), rx=a + .031, ry=b + .031, w=w_torso, n=(0, 0, 1)), dict(c=(0, .005, 1.125), rx=a + .027, ry=b + .027, w=w_torso, n=(0, 0, 1))], 'sash', seg=24)
    loft([dict(c=(0, .005, 1.058), rx=a + .034, ry=b + .034, w=w_torso, n=(0, 0, 1)), dict(c=(0, .005, 1.094), rx=a + .034, ry=b + .034, w=w_torso, n=(0, 0, 1))], 'leather', seg=24)
    box((0, -b - .033, 1.076), (.05, .012, .03), 'bronze', w_torso); ellipsoid((.032, -b - .036, 1.076), (.012, .008, .012), 'bronze', w_torso, seg=8, rings=4)
    # 甲裙
    for i in range(4):
        z = 1.01 - i * .078; t = i / 3; ring(z, 24 + i, .09, .182 + .034 * t, .136 + .04 * t, w_skirt, stagger=.5 * (i % 2))
    for i in range(2):                       # 前襠：正面多垂兩排
        z = .70 - i * .078; ring(z, 28, .09, .222 + .012 * i, .182 + .014 * i, w_skirt, skip=lambda a_, p: p.y > 0 or abs(p.x) > .1, stagger=.5 * (i % 2))
    # 披膊
    for s, k in ((1, 'L'), (-1, 'R')):
        sho, elb = J['sho' + k], J['elb' + k]; n, u, v = frame(elb - sho); U = 'upperarm.' + k
        if u.x * s < 0: u, v = -u, -v
        ellipsoid(sho + V((s * .0, 0, .018)), (.07, .074, .034), 'lacquer', {'chest': .5, U: .5}, seg=12, rings=6)
        for r in range(4):
            c0 = sho + n * (.045 + r * .05); rr = .08 - r * .003; cnt = 7
            for i in range(cnt):
                a = rad(-118 + 236 * (i + .5) / cnt); d = u * math.cos(a) + v * math.sin(a)
                plate(c0 + d * (rr + (.003 if r == 3 else 0)), d, -n, rr * rad(236) / cnt * 1.14, rr * rad(236) / cnt * 1.14, .062, .006 if r == 3 else .005, 'patina' if r == 3 else 'lacquer', {U: 1} if r else {'chest': .4, U: .6}, lift=.005, stitch=None if r == 3 else 'stitch')

def sword():
    w = {'hips': 1}; a, b = V((.215, -.07, 1.03)), V((.235, .36, .58)); d = (b - a).normalized()
    loft([dict(c=a, rx=.024, ry=.009, w=w), dict(c=a.lerp(b, .5), rx=.022, ry=.008, w=w), dict(c=b, rx=.016, ry=.007, w=w), dict(c=b + d * .02, rx=.006, ry=.004, w=w)], 'scabbard', seg=8)
    loft([dict(c=a - d * .005, rx=.036, ry=.012, w=w), dict(c=a - d * .02, rx=.036, ry=.012, w=w)], 'bronze', seg=8)
    loft([dict(c=a - d * .02, rx=.011, ry=.011, w=w), dict(c=a - d * .13, rx=.012, ry=.012, w=w)], 'lace', seg=8)
    loft([dict(c=a - d * .13, rx=.022, ry=.022, w=w), dict(c=a - d * .145, rx=.02, ry=.02, w=w)], 'bronze', seg=10)
    loft([dict(c=(.2, -.05, 1.07), rx=.004, ry=.012, w=w), dict(c=a.lerp(b, .12), rx=.004, ry=.012, w=w)], 'leather', seg=6)

def halberd():
    """戟：矛頭加橫出的戈。先在「柄直立、戈刃朝前」的座標裡建，再轉到手握的靜止姿勢（柄朝前平放）"""
    w = {'hand.R': 1}; grip = V((-.27, -.03, .825)); GZ = 1.0
    tf = Matrix.Translation(grip) @ Matrix.Rotation(rad(90), 4, 'X') @ Matrix.Translation((0, 0, -GZ))
    n0 = len(M.v)
    rings = [dict(c=(0, 0, z), rx=r, ry=r, w=w, n=(0, 0, 1)) for z, r in ((.0, .004), (.1, .017), (.13, .019), (.15, .0165), (2.5, .0155))]
    loft(rings[:3], 'bronze', seg=10); loft(rings[2:], 'shaft', seg=10)
    for z in (.6, 1.35, 2.05, 2.2): loft([dict(c=(0, 0, z), rx=.018, ry=.018, w=w, n=(0, 0, 1)), dict(c=(0, 0, z + .05), rx=.018, ry=.018, w=w, n=(0, 0, 1))], 'lace', seg=10, caps=False)
    # 矛頭：銅骹加菱形刃
    loft([dict(c=(0, 0, 2.47), rx=.019, ry=.019, w=w, n=(0, 0, 1)), dict(c=(0, 0, 2.58), rx=.014, ry=.014, w=w, n=(0, 0, 1)), dict(c=(0, 0, 2.6), rx=.03, ry=.008, w=w, n=(0, 0, 1)),
          dict(c=(0, 0, 2.7), rx=.027, ry=.007, w=w, n=(0, 0, 1)), dict(c=(0, 0, 2.86), rx=.002, ry=.001, w=w, n=(0, 0, 1))], 'bronze_blade', seg=4, smooth_=False)
    # 戈：援（橫刃）、胡（沿柄下垂）、內（柄後突出）
    prism([(.09, 2.385), (.09, 2.44), (-.02, 2.445), (-.1, 2.462), (-.2, 2.487), (-.262, 2.512), (-.215, 2.452), (-.12, 2.405), (-.045, 2.378), (-.034, 2.3), (-.03, 2.2), (-.017, 2.2), (-.017, 2.385)], -.005, .005, 'bronze_blade', w)
    # 紅纓
    loft([dict(c=(0, 0, 2.2), rx=.02, ry=.02, w=w, n=(0, 0, -1)), dict(c=(0, 0, 2.17), rx=.034, ry=.034, w=w, n=(0, 0, -1)), dict(c=(0, 0, 2.08), rx=.03, ry=.03, w=w, n=(0, 0, -1)), dict(c=(0, 0, 1.98), rx=.012, ry=.012, w=w, n=(0, 0, -1))], 'tassel', seg=9)
    for i in range(n0, len(M.v)): M.v[i] = tf @ M.v[i]

def rotm(axis, deg): return Matrix.Rotation(rad(deg), 4, axis)
def about(p, m): return Matrix.Translation(p) @ m @ Matrix.Translation(-p)
GUARD_L = dict(upper=[('Z', -28), ('X', -6)], fore=[('X', -72)])
def qmat(lst):
    m = Matrix.Identity(4)
    for ax, d in lst: m = rotm(ax, d) @ m
    return m

def shield():
    """雙弧漆盾：綁在左前臂。先在持盾姿勢裡擺好，再反推回靜止姿勢"""
    Mu = about(J['shoL'], qmat(GUARD_L['upper'])); Mf = Mu @ about(J['elbL'], qmat(GUARD_L['fore']))
    e, wr = Mf @ J['elbL'], Mf @ J['wriL']; f = wr - e; fh = V((f.x, f.y, 0)).normalized(); nrm = V((-fh.y, fh.x, 0))
    if nrm.y > 0: nrm = -nrm
    right = Z.cross(nrm).normalized(); c = e.lerp(wr, .6) + nrm * .07 + Z * -.1
    Wd, H, NX, NZ = .5, .84, 12, 16; prof = [1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, .99, .9, .78, .8, .74, .46]
    w = {'forearm.L': 1}; inv = Mf.inverted()
    def P(i, j, back):
        hw = Wd / 2 * prof[j]; x = (i / NX * 2 - 1) * hw; z = (j / NZ - .5) * H
        bulge = .055 * (1 - (x / (Wd / 2)) ** 2) + .012 * math.exp(-(x / .03) ** 2)
        return inv @ (c + right * x + Z * z + nrm * (bulge - (.012 if back else 0)))
    F = [[M.vert(P(i, j, 0), w) for i in range(NX + 1)] for j in range(NZ + 1)]; B = [[M.vert(P(i, j, 1), w) for i in range(NX + 1)] for j in range(NZ + 1)]
    for j in range(NZ):
        for i in range(NX):
            uv = [((i + di) / NX * prof[j + dj] + (1 - prof[j + dj]) / 2, (j + dj) / NZ) for di, dj in ((0, 0), (1, 0), (1, 1), (0, 1))]
            M.face((F[j][i], F[j][i + 1], F[j + 1][i + 1], F[j + 1][i]), 'shield', True, uv); M.face((B[j][i], B[j + 1][i], B[j + 1][i + 1], B[j][i + 1]), 'leather', True)
    for j in range(NZ):
        for i in (0, NX): M.face((F[j][i], F[j + 1][i], B[j + 1][i], B[j][i]), 'lace', False)
    for i in range(NX):
        for j in (0, NZ): M.face((F[j][i], B[j][i], B[j][i + 1], F[j][i + 1]), 'lace', False)
    n0 = len(M.v); ellipsoid(c + nrm * .07, (.05, .05, .022), 'bronze', w, seg=12, rings=5, rot=Matrix((right, Z, nrm)).transposed().to_3x3())
    for i in range(n0, len(M.v)): M.v[i] = inv @ M.v[i]


def helmet2(C):
    """銅兜鍪：整塊鑄成的圓頂，銅綠包邊，頂上插馬鬃，後垂甲片護頸"""
    w = {'head': 1}; z0 = C.z + .036; R = (.097, .112, .1); c0 = V((0, .006, z0))
    ellipsoid(c0, None, 'bronze_old', w, seg=28, rings=16, deform=lambda d: V((d.x * R[0], d.y * R[1], max(0., d.z) * R[2])) * (1 + .03 * math.exp(-(d.x / .1) ** 2) * smooth(0, .3, d.z)))
    for z, k in ((-.004, .004), (.04, .002)):
        f = math.sqrt(1 - (max(0, z) / R[2]) ** 2)
        loft([dict(c=c0 + V((0, 0, z - .011)), rx=R[0] * f + k, ry=R[1] * f + k, w=w, n=(0, 0, 1)), dict(c=c0 + V((0, 0, z + .011)), rx=R[0] * f + k, ry=R[1] * f + k, w=w, n=(0, 0, 1))], 'patina', seg=28)
    for i in range(14):
        a = i / 14 * math.tau; e = rad(11); ellipsoid(c0 + V((R[0] * math.cos(e) * math.cos(a), R[1] * math.cos(e) * math.sin(a), R[2] * math.sin(e))) * 1.01, (.006, .006, .006), 'bronze', w, seg=6, rings=4)
    for ri in range(3):
        z = z0 - .034 - ri * .042; n = 12 + ri; a0, a1 = rad(-36 - ri * 4), rad(216 + ri * 4); rx, ry = R[0] + .002 + ri * .006, R[1] + .002 + ri * .008
        for i in range(n):
            a = a0 + (a1 - a0) * (i + .5) / n; c = V((rx * math.cos(a), .006 + ry * math.sin(a), z)); nrm = V((ry * math.cos(a), rx * math.sin(a), 0)).normalized() + V((0, 0, -.14))
            wd = math.hypot(rx * math.sin(a), ry * math.cos(a)) * (a1 - a0) / n * 1.12
            plate(c, nrm, Z, wd, wd, .05, .005, 'bronze_old' if ri == 0 else 'lacquer', w, lift=.004, bevel=.004, stitch=None if ri == 0 else 'stitch')
    top = c0 + V((0, 0, R[2] * 1.03))
    loft([dict(c=top + V((0, 0, -.012)), rx=.02, ry=.02, w=w, n=(0, 0, 1)), dict(c=top + V((0, 0, .035)), rx=.011, ry=.011, w=w, n=(0, 0, 1))], 'patina', seg=10)
    for dx, dy, k in ((0, 0, 1), (.014, .01, .88), (-.014, .012, .92), (.007, -.01, .78), (-.008, .02, 1.08), (.02, .02, .7), (-.021, .0, .76)):
        loft([dict(c=top + V((dx * .3, 0, .03)), rx=.008, ry=.008, w=w), dict(c=top + V((dx, .012 + dy, .1 * k)), rx=.024, ry=.022, w=w), dict(c=top + V((dx * 1.6, .06 + dy, .125 * k)), rx=.028, ry=.022, w=w),
              dict(c=top + V((dx * 2.2, .12 + dy, .08 * k)), rx=.022, ry=.017, w=w), dict(c=top + V((dx * 2.6, .16 + dy, -.02 * k)), rx=.004, ry=.004, w=w)], 'plume', seg=7)
    loft([dict(c=(.086, -.012, z0 - .03), rx=.006, ry=.003, w=w), dict(c=(.068, -.05, 1.555), rx=.006, ry=.003, w=w), dict(c=(.0, -.084, 1.523), rx=.006, ry=.003, w=w),
          dict(c=(-.068, -.05, 1.555), rx=.006, ry=.003, w=w), dict(c=(-.086, -.012, z0 - .03), rx=.006, ry=.003, w=w)], 'leather', seg=6)

def crossbow():
    """弩：左手提著，弩臂朝前"""
    w = {'hand.L': 1}; h = V((.27, -.03, .825)); P = lambda x, y, z: h + V((x, y, z))
    loft([dict(c=P(0, .3, .0), rx=.016, ry=.026, w=w, n=(0, -1, 0)), dict(c=P(0, .2, .0), rx=.02, ry=.03, w=w, n=(0, -1, 0)), dict(c=P(0, -.05, .0), rx=.019, ry=.022, w=w, n=(0, -1, 0)),
          dict(c=P(0, -.44, .006), rx=.017, ry=.018, w=w, n=(0, -1, 0)), dict(c=P(0, -.5, .008), rx=.012, ry=.014, w=w, n=(0, -1, 0))], 'wood', seg=8)
    box(P(0, .07, .026), (.03, .1, .022), 'bronze', w); box(P(0, .09, -.04), (.008, .012, .06), 'bronze', w, Matrix.Rotation(rad(-20), 3, 'X'))
    box(P(0, -.47, .012), (.05, .04, .03), 'bronze', w)
    rings = []
    for i in range(13):
        t = i / 12 * 2 - 1; rings.append(dict(c=P(t * .5, -.47 + .17 * t * t, .014), rx=.011 - .004 * abs(t), ry=.02 - .011 * abs(t), w=w))
    loft(rings, 'wood', seg=8)
    for sx in (-1, 1): loft([dict(c=P(sx * .5, -.3, .014), rx=.0025, ry=.0025, w=w), dict(c=P(0, -.3, .03), rx=.0025, ry=.0025, w=w)], 'string', seg=5)

def kit():
    """箭箙、斜背帶、乾糧袋"""
    a, b = V((.11, .165, 1.02)), V((-.14, .175, 1.5)); d = (b - a).normalized()
    loft([dict(c=a - d * .02, rx=.035, ry=.03, w=w_torso), dict(c=a, rx=.05, ry=.042, w=w_torso), dict(c=a.lerp(b, .5), rx=.052, ry=.044, w=w_torso), dict(c=b, rx=.056, ry=.046, w=w_torso)], 'leather', seg=12)
    for t in (.12, .88): loft([dict(c=a.lerp(b, t - .02), rx=.056, ry=.048, w=w_torso), dict(c=a.lerp(b, t + .02), rx=.056, ry=.048, w=w_torso)], 'scabbard', seg=12, caps=False)
    n, u, v = frame(d)
    for i in range(7):
        ang = i / 7 * math.tau; o = u * math.cos(ang) * .03 + v * math.sin(ang) * .024; tip = b + o * 1.5 + d * (.2 + .03 * (i % 3))
        loft([dict(c=b + o - d * .05, rx=.004, ry=.004, w=w_torso), dict(c=tip, rx=.004, ry=.004, w=w_torso)], 'wood', seg=5)
        R = Matrix((u, v, d)).transposed() @ Matrix.Rotation(ang, 3, 'Z')
        for k in range(2): box(tip - d * .05, (.03, .003, .09), 'fletch', w_torso, R @ Matrix.Rotation(rad(90 * k), 3, 'Z'))
    def front(x, z):
        ra, rb = torso_r(z); ra += .034; rb += .034; return V((x, .005 - rb * math.sqrt(max(0, 1 - (x / ra) ** 2)), z))
    def back(x, z):
        ra, rb = torso_r(z); ra += .034; rb += .034; return V((x, .005 + rb * math.sqrt(max(0, 1 - (x / ra) ** 2)), z))
    pts = [back(-.12, 1.4), V((-.125, .04, 1.492)), V((-.12, -.06, 1.485)), front(-.1, 1.41), front(-.03, 1.3), front(.05, 1.2), front(.13, 1.12), V((.2, .01, 1.07)), back(.13, 1.08)]
    loft([dict(c=p, rx=.019, ry=.0045, w=w_torso) for p in pts], 'leather', seg=6)
    ellipsoid((.2, .11, .97), (.06, .055, .07), 'bag', {'hips': 1}, seg=10, rings=7); loft([dict(c=(.2, .11, 1.03), rx=.022, ry=.02, w={'hips': 1}), dict(c=(.2, .1, 1.075), rx=.03, ry=.026, w={'hips': 1})], 'bag', seg=8)

# ---------------------------------------------------------------- 貼圖
def textures():
    n = 256; y, x = np.mgrid[0:n, 0:n] / n * math.tau
    h = (np.sin(x * 16) * .5 + .5) * (np.sin(y * 16 + np.sin(x * 16) * 1.2) * .5 + .5) + np.random.default_rng(3).random((n, n)) * .25
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0); nz = np.ones_like(h) * .55; L = np.sqrt(gx * gx + gy * gy + nz * nz)
    img = np.stack([(-gx / L * .5 + .5), (gy / L * .5 + .5), nz / L * .5 + .5], -1); Image.fromarray((img * 255).astype(np.uint8)).save(OUT + '/cloth_n.png')
    W, H = 512, 1024; im = Image.new('RGB', (W, H), (26, 17, 14)); d = ImageDraw.Draw(im); red, och = (168, 36, 24), (201, 160, 84)
    d.rectangle((0, 0, W - 1, H - 1), outline=red, width=26); d.rectangle((40, 40, W - 41, H - 41), outline=och, width=5); d.rectangle((54, 54, W - 55, H - 55), outline=red, width=5)
    d.rectangle((W // 2 - 18, 60, W // 2 + 18, H - 60), fill=red); d.line((W // 2, 60, W // 2, H - 60), fill=och, width=4)
    def swirl(cx, cy, r, flip, col, wd=9):
        pts = []
        for i in range(60):
            t = i / 59; a = t * 4.4 * (flip or 1); rr = r * (1 - t * .78); pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
        d.line(pts, fill=col, width=wd, joint='curve')
    for cy in (190, 360, 530, 700, 860):
        for sx in (-1, 1):
            cx = W // 2 + sx * 128; swirl(cx, cy, 62, sx, red); swirl(cx + sx * 12, cy + 70, 30, -sx, och, 6)
            d.polygon([(cx - sx * 70, cy - 76), (cx + sx * 40, cy - 92), (cx + sx * 76, cy - 70), (cx + sx * 30, cy - 80)], fill=red)
    rng = np.random.default_rng(5); a = np.asarray(im).astype(np.float32); a *= (.86 + rng.random((H, W, 1)) * .22)
    for _ in range(160):                              # 磨損刮痕
        x0, y0 = rng.integers(0, W), rng.integers(0, H); ln = rng.integers(8, 60); ang = rng.random() * 3.14
        for t in range(ln):
            xx, yy = int(x0 + math.cos(ang) * t), int(y0 + math.sin(ang) * t)
            if 0 <= xx < W and 0 <= yy < H: a[yy, xx] = a[yy, xx] * .5 + np.array([96, 74, 56]) * .5
    Image.fromarray(a.clip(0, 255).astype(np.uint8)).save(OUT + '/shield.png')

def face_texture():
    im = Image.open(REF).convert('RGB'); x0, y0, w_, h_, k = 248, 160, 48, 60, 8
    a = np.asarray(im.crop((x0, y0, x0 + w_, y0 + h_)).resize((w_ * k, h_ * k), Image.LANCZOS)).astype(np.float32)
    skin = np.median(a[int(22 * k):int(30 * k), int(8 * k):int(14 * k)].reshape(-1, 3), 0)
    yy, xx = np.mgrid[0:h_ * k, 0:w_ * k] / k; r = np.sqrt(((xx - 23.5) / 22.5) ** 2 + ((yy - 30) / 36) ** 2); m = np.clip((1.0 - r) / .16, 0, 1)[..., None]
    m *= np.clip((yy - 1.5) / 3, 0, 1)[..., None]                    # 冑沿以上不要
    Image.fromarray((a * m + skin * (1 - m)).clip(0, 255).astype(np.uint8)).save(OUT + '/face.png'); return skin
def lin(h):
    c = [((h >> s) & 255) / 255 for s in (16, 8, 0)]; return [x / 12.92 if x < .04045 else ((x + .055) / 1.055) ** 2.4 for x in c] + [1]
MATS = dict(  # 顏色, 金屬度, 粗糙度
    skin=(0xc08f68, 0, .68), robe=(0xb3a37f, 0, .93), collar=(0xc9bd9c, 0, .92), trousers=(0x5d553a, 0, .93), puttee=(0x5a3828, 0, .72), shoe=(0x54331f, 0, .7), sole=(0x2e2018, 0, .9),
    lacquer=(0x5e261f, 0, .5), lace=(0x8c7650, 0, .85), iron=(0x62646a, .9, .46), iron_dark=(0x26262a, .6, .6), bronze=(0x9a7d3c, 1, .42), bronze_blade=(0xb6b4a8, 1, .3),
    leather=(0x5e3d27, 0, .68), shaft=(0x5c3722, 0, .6), hair=(0x14100e, 0, .7), eye=(0xcfc8bc, 0, .4), tassel=(0x9a875e, 0, .95), scabbard=(0x5a2a20, 0, .4), shield=(0xffffff, 0, .36), face=(0xffffff, 0, .7), stitch=(0x2c1512, 0, .8), bronze_old=(0x7f6d3b, .85, .46), patina=(0x5d866b, .3, .7), plume=(0x3e2c1e, 0, .75), sash=(0x2c3242, 0, .9),
    wood=(0x6c4428, 0, .6), string=(0xd9d1b8, 0, .9), fletch=(0xd6d2c4, 0, .9), bag=(0xb7a882, 0, .95),
)
def material(name):
    col, met, rough = MATS[name]; m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = lin(col); b.inputs['Metallic'].default_value = met; b.inputs['Roughness'].default_value = rough
    def tex(path, cs):
        t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path); t.image.colorspace_settings.name = cs; return t
    if name == 'face': m.node_tree.links.new(tex(OUT + '/face.png', 'sRGB').outputs['Color'], b.inputs['Base Color'])
    if name == 'shield': m.node_tree.links.new(tex(OUT + '/shield.png', 'sRGB').outputs['Color'], b.inputs['Base Color'])
    if name in ('robe', 'trousers', 'collar', 'sash', 'bag'):
        nm = m.node_tree.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = .8
        m.node_tree.links.new(tex(OUT + '/cloth_n.png', 'Non-Color').outputs['Color'], nm.inputs['Color']); m.node_tree.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    return m

# ---------------------------------------------------------------- 組裝
bpy.ops.wm.read_factory_settings(use_empty=True)
textures(); sk = face_texture(); MATS['skin'] = ((int(sk[0]) << 16) | (int(sk[1]) << 8) | int(sk[2]), 0, .7); print('skin', sk); body(); HC = head(); helmet2(HC); armor(); sword(); halberd(); crossbow(); kit()

me = bpy.data.meshes.new('wuzu'); me.from_pydata([tuple(v) for v in M.v], [], M.f); me.update()
for n in M.mats: me.materials.append(material(n))
uvl = me.uv_layers.new(name='UVMap'); ca = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
for i, c in enumerate(M.col): ca.data[i].color = (c[0] ** 2.2, c[1] ** 2.2, c[2] ** 2.2, 1)
me.color_attributes.active_color = ca; me.color_attributes.render_color_index = 0
for p, mi, sm, uv in zip(me.polygons, M.fm, M.fs, M.fuv):
    p.material_index = mi; p.use_smooth = sm
    if uv:
        for li, t in zip(p.loop_indices, uv): uvl.data[li].uv = t
bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new('wuzu', me); bpy.context.collection.objects.link(ob)
for name, *_ in BONES: ob.vertex_groups.new(name=name)
for i, w in enumerate(M.w):
    t = sum(w.values())
    for k, v in w.items():
        if v > 0: ob.vertex_groups[k].add([i], v / t, 'REPLACE')

ad = bpy.data.armatures.new('rig'); arm = bpy.data.objects.new('rig', ad); bpy.context.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
for name, h, t, par in BONES:
    b = ad.edit_bones.new(name); b.head = J[h]; b.tail = J[t]
    if par: b.parent = ad.edit_bones[par]
bpy.ops.object.mode_set(mode='OBJECT')
ob.parent = arm; ob.modifiers.new('arm', 'ARMATURE').object = arm

# ---------------------------------------------------------------- 動作
REST = {b.name: b.matrix_local.to_3x3() for b in ad.bones}
def pose(p, loc=(0, 0, 0)):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'; q = Quaternion()
        for ax, d in p.get(pb.name, []): q = Quaternion(REST[pb.name].inverted() @ {'X': X, 'Y': Y, 'Z': Z}[ax], rad(d)) @ q
        pb.rotation_quaternion = q; pb.location = (REST[pb.name].inverted() @ V(loc)) if pb.name == 'hips' else (0, 0, 0)
def key(f):
    for pb in arm.pose.bones: pb.keyframe_insert('rotation_quaternion', frame=f); pb.keyframe_insert('location', frame=f)
arm.animation_data_create()
def action(name, frames, fn):
    a = bpy.data.actions.new(name); arm.animation_data.action = a
    for f in frames: p, loc = fn(f); pose(p, loc); key(f)
    arm.animation_data.action = None; tr = arm.animation_data.nla_tracks.new(); tr.name = name; tr.strips.new(name, 1, a); tr.mute = True

def guard(extra=None, r=(12, -97, -5)):
    p = {'upperarm.L': [('X', 6)], 'forearm.L': [('X', -24)], 'hand.L': [('X', 40)], 'upperarm.R': [('X', r[0])], 'forearm.R': [('X', r[1])], 'hand.R': [('X', r[2])]}
    p.update(extra or {}); return p
def idle(f):
    b = math.sin((f - 1) / 48 * math.tau)
    return guard({'chest': [('X', 1 + b)], 'head': [('X', -1 - b * .5)]}, r=(12, -97 - b * 1.5, -6 + b * .5)), (0, 0, -.004 + .002 * b)
def walk(f):
    ph = (f - 1) / 24 * math.tau; s, c = math.sin(ph), math.cos(ph); P = {}
    for k, sg in (('L', 1), ('R', -1)):
        th = -26 * s * sg; kn = 8 + 46 * max(0., c * sg) ** 1.4
        P['thigh.' + k] = [('X', th)]; P['shin.' + k] = [('X', kn)]; P['foot.' + k] = [('X', -(th + kn) * .55 - 6 * max(0., -c * sg))]
    b = math.cos(ph * 2)
    P.update({'upperarm.L': [('X', 6 + 7 * s)], 'forearm.L': [('X', -26 + 4 * s)], 'hips': [('Z', 5 * s), ('X', 3)], 'spine': [('Z', -5 * s)], 'chest': [('Z', -4 * s), ('X', 3)], 'head': [('Z', 4 * s), ('X', -4)]})
    return guard(P, r=(12 + 2 * b, -95 - 3 * b, -9 + b)), (0, 0, -.022 + .014 * b)
ATK = {
    1: (guard(), (0, 0, 0)),
    8: (guard({'hips': [('Z', -14)], 'chest': [('Z', -18), ('X', -3)], 'head': [('Z', 26)], 'upperarm.R': [('X', 48)], 'forearm.R': [('X', -70)], 'hand.R': [('X', 16)],
               'thigh.L': [('X', -8)], 'shin.L': [('X', 10)], 'thigh.R': [('X', 8)], 'shin.R': [('X', 14)], 'foot.R': [('X', -14)]}), (0, .05, -.02)),
    13: (guard({'hips': [('Z', 10)], 'spine': [('X', 6)], 'chest': [('Z', 16), ('X', 8)], 'head': [('Z', -22), ('X', -10)], 'upperarm.R': [('X', -42)], 'forearm.R': [('X', -12)], 'hand.R': [('X', 40)],
                'thigh.L': [('X', -44)], 'shin.L': [('X', 52)], 'foot.L': [('X', -8)], 'thigh.R': [('X', 24)], 'shin.R': [('X', 6)], 'foot.R': [('X', -26)]}), (0, -.24, -.075)),
    17: (guard({'hips': [('Z', 9)], 'spine': [('X', 5)], 'chest': [('Z', 14), ('X', 7)], 'head': [('Z', -20), ('X', -9)], 'upperarm.R': [('X', -38)], 'forearm.R': [('X', -16)], 'hand.R': [('X', 40)],
                'thigh.L': [('X', -42)], 'shin.L': [('X', 50)], 'foot.L': [('X', -8)], 'thigh.R': [('X', 23)], 'shin.R': [('X', 6)], 'foot.R': [('X', -25)]}), (0, -.23, -.072)),
    30: (guard(), (0, 0, 0)),
}
action('Idle', range(1, 50, 4), idle); action('Walk', range(1, 26, 2), walk); action('Attack', sorted(ATK), lambda f: ATK[f])
pose(guard()); bpy.context.scene.render.fps = 24

bpy.ops.export_scene.gltf(filepath=OUT + '/wuzu.glb', export_animation_mode='NLA_TRACKS', export_yup=True, export_apply=False, export_image_format='AUTO', export_vertex_color='ACTIVE', export_all_vertex_colors=False)
me.calc_loop_triangles(); print('verts', len(me.vertices), 'tris', len(me.loop_triangles), 'size', os.path.getsize(OUT + '/wuzu.glb'))
