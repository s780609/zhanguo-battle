"""
戰國 戰馬 (駕車的服馬) —— 棗騮馬 + 轡頭、頸帶、胸帶、鞍墊、肚帶、鞧帶
執行:  python build_horse.py (pip 的 bpy)    需要 soldier_core.py、horse_sdf.py、organic/horse.npz (由 build_horse_organic.py 產生)
輸出: horse.blend (含程序化材質) / horse.gltf (烘好的貼圖)

座標: Z 向上, 馬頭朝 -Y, 馬的左側 = +X, 原點在軀幹中段正下方的地面; 鬐甲高 1.42 公尺。
骨頭 (25): root / body chest hind / neck1 neck2 head / tail1 tail2 /
           f_upper f_fore f_cannon f_pastern (.L .R 前肢: 肩-肘-腕-球節) / h_thigh h_gaskin h_cannon h_pastern (.L .R 後肢: 髖-膝-飛節-球節)
部件: Horse (馬身) / Mane (鬃與額毛) / Tail (尾) / Harness (鞍轡, 可隱藏) / Reins (由銜到衡的轡繩, 可隱藏)
動作: Idle / Walk (32 格循環) / Gallop (16 格循環)

UNIT=armored python build_horse.py  ->  horse_armored.blend / horse_armored.gltf  (重騎兵的披甲戰馬; 馬甲與鞍具寫在 horse_barding.py)
    同一匹馬身和貼圖, 多兩根骨頭: saddle (騎者的坐點) / rein (韁繩末端, 有騎者時移到他的左手)
    部件: Chamfron (面簾) / Crinet (頸甲) / Peytral (當胸) / Crupper (搭後) / Saddle (鞍與鞍韉) / Tack (轡頭、肚帶) / Reins (韁繩) / WrapTail (束尾)
UNIT=riding python build_horse.py  ->  horse_riding.blend / horse_riding.gltf  (趙國胡服騎射的戰馬: 不披甲, 留著鬃毛)
    骨頭同披甲戰馬 (saddle、rein); 部件: Saddle (鞍與鞍韉) / Tack (轡頭、肚帶、攀胸、鞧帶、銅泡與垂飾) / Reins (韁繩) / WrapTail (束尾)
"""
import soldier_core as core
from soldier_core import *
from soldier_core import _finish
import horse_sdf as H

ARMORED = os.environ.get('UNIT') == 'armored'    # UNIT=armored: 重騎兵的披甲戰馬 (同一匹馬身, 換成面簾、頸甲、當胸、搭後與鞍)
YAN = os.environ.get('UNIT') == 'yan'            # UNIT=yan: 燕國北騎的戰馬 (深色馬身、長鬃; 騎乘戰馬的鞍具再加行囊、銅鈴、馬鐙, 寫在 horse_yan.py)
RIDING = os.environ.get('UNIT') == 'riding' or YAN      # UNIT=riding: 趙國胡服騎射的戰馬 (同一匹馬身, 不披甲: 鞍、鞍韉、攀胸、鞧帶)
SADDLED = ARMORED or RIDING

J = {k: Vector(v) for k, v in H.J.items()}
BONES.clear()
bone('root', (0, 0, 0), (0, 0.3, 0), None)
bone('body', (0, 0.10, 1.15), (0, -0.20, 1.15), 'root')
bone('chest', (0, -0.20, 1.17), (0, -0.45, 1.20), 'body')
bone('hind', (0, 0.30, 1.18), (0, 0.75, 1.22), 'body')
bone('neck1', J['neck0'], J['neck1'], 'chest')
bone('neck2', J['neck1'], J['poll'], 'neck1')
bone('head', J['poll'], J['muzzle'], 'neck2')
TAILM = Vector((0, 0.865, 1.02))
bone('tail1', J['dock'], TAILM, 'hind')
bone('tail2', TAILM, (0, 0.90, 0.50), 'tail1')
for s, sfx in ((1, '.L'), (-1, '.R')):
    def jm(k):
        return Vector((s * J[k].x, J[k].y, J[k].z))
    bone('f_upper' + sfx, jm('shoulder'), jm('elbow'), 'chest')
    bone('f_fore' + sfx, jm('elbow'), jm('knee'), 'f_upper' + sfx)
    bone('f_cannon' + sfx, jm('knee'), jm('f_fet'), 'f_fore' + sfx)
    bone('f_pastern' + sfx, jm('f_fet'), jm('f_hoof'), 'f_cannon' + sfx)
    bone('h_thigh' + sfx, jm('hip'), jm('stifle'), 'hind')
    bone('h_gaskin' + sfx, jm('stifle'), jm('hock'), 'h_thigh' + sfx)
    bone('h_cannon' + sfx, jm('hock'), jm('h_fet'), 'h_gaskin' + sfx)
    bone('h_pastern' + sfx, jm('h_fet'), jm('h_hoof'), 'h_cannon' + sfx)

mat('skin_horse', (0.10, 0.035, 0.015), 0.64, vcol=True)
mat('h_leather', (0.085, 0.040, 0.020), 0.62)
mat('pad', (0.300, 0.220, 0.120), 0.95)
mat('h_eye', (0.010, 0.006, 0.004), 0.06)

NECK_B = J['neck0']
NECK_D = (J['poll'] - J['neck0']).normalized()
NECK_UP = Vector((0, NECK_D.z, -NECK_D.y))            # 垂直頸軸、指向頸脊 (上後方)
HD = Vector((0, H.HEAD.d[0], H.HEAD.d[1]))            # 頭軸 (項 -> 口鼻)
HF = Vector((0, H.HEAD.n[0], H.HEAD.n[1]))            # 額面的朝向 (前上方)


def hp(s, n=0.0, x=0.0):
    return Vector(H.hpt(s, n, x))


def horse_w(co):
    """蒙皮權重 (依 rest 位置)"""
    x, y, z = co
    ax = abs(x)
    sfx = '.L' if x >= 0 else '.R'
    s = (co - NECK_B).dot(NECK_D)
    hd = sstep(-0.035, 0.035, (y - H.HEAD_CUT[0][0]) * H.HEAD_CUT[1][0] + (z - H.HEAD_CUT[0][1]) * H.HEAD_CUT[1][1])
    n2 = sstep(0.26, 0.44, s) * sstep(-0.52, -0.64, y)
    n1 = sstep(-0.04, 0.16, s) * sstep(-0.34, -0.46, y)
    w = {'head': hd, 'neck2': (1 - hd) * n2, 'neck1': (1 - hd) * (1 - n2) * n1}
    R = (1 - hd) * (1 - n2) * (1 - n1)
    low = max(sstep(0.05, 0.10, ax), sstep(0.76, 0.70, z))
    if y < 0.10:                                     # 前肢
        gate = sstep(-0.26, -0.36, y)
        L = gate * max(sstep(0.84, 0.77, z) * low, 0.85 * sstep(1.10, 0.84, z) * sstep(0.10, 0.17, ax))
        t1, t2, t3 = sstep(0.92, 0.80, z), sstep(0.49, 0.39, z), sstep(0.18, 0.10, z)
        names = ('f_upper', 'f_fore', 'f_cannon', 'f_pastern')
    else:                                            # 後肢
        gate = sstep(0.26, 0.38, y)
        L = gate * max(sstep(0.92, 0.84, z) * low, 0.85 * sstep(1.16, 0.90, z) * sstep(0.10, 0.17, ax))
        t1, t2, t3 = sstep(0.93, 0.78, z), sstep(0.57, 0.45, z), sstep(0.20, 0.11, z)
        names = ('h_thigh', 'h_gaskin', 'h_cannon', 'h_pastern')
    w[names[0] + sfx] = R * L * (1 - t1)
    w[names[1] + sfx] = R * L * t1 * (1 - t2)
    w[names[2] + sfx] = R * L * t2 * (1 - t3)
    w[names[3] + sfx] = R * L * t3
    T_ = R * (1 - L)
    tc, th = sstep(-0.05, -0.30, y), sstep(0.15, 0.40, y)
    w['chest'], w['hind'], w['body'] = T_ * tc, T_ * th, T_ * (1 - tc - th)
    return w


def tail_w(co):
    t = sstep(1.12, 0.92, co.z)
    a = sstep(0.775, 0.745, co.y)
    return {'hind': a, 'tail1': (1 - a) * (1 - t), 'tail2': (1 - a) * t}


def rein_w(co):
    t = sstep(-1.05, -0.55, co.y)
    return {'head': 1 - t, 'chest': t}


def surf(c, dirs, lift=0.0):
    dirs = np.array([tuple(Vector(d).normalized()) for d in dirs])
    p = H.surface(tuple(c), dirs)
    n = H.normal(p)
    return [Vector(q) + Vector(m) * lift for q, m in zip(p, n)], [Vector(m) for m in n]


def ring(c, e1, e2, a0, a1, n, lift=0.006):
    """以 c 為心、在 e1-e2 平面上由角度 a0 掃到 a1, 取馬身表面上的一圈點"""
    e1, e2 = Vector(e1), Vector(e2)
    return surf(c, [e1 * cos(radians(a0 + (a1 - a0) * k / (n - 1))) + e2 * sin(radians(a0 + (a1 - a0) * k / (n - 1))) for k in range(n)], lift)


def strap(P, pn, width, mat_name='h_leather', closed=False, thick=0.006):
    ribbon(P, pn[0], pn[1], width, thick, mat_name, closed=closed)


def o_ring(P, c, n, r=0.022, t=0.0045):
    M = frame(Vector(c) + Vector(n) * 0.008, n)
    tube(P, [(r * cos(a), r * sin(a), 0) for a in [2 * pi * k / 12 for k in range(12)]], t, 'bronze', seg=5, closed=True, M=M)


def buckle(P, c, n, along):
    M = frame(Vector(c) + Vector(n) * 0.007, n, along)
    box(P, (0, 0, 0), (0.040, 0.050, 0.007), 'bronze', M=M)
    box(P, (0, 0, 0.001), (0.022, 0.030, 0.008), 'h_leather', M=M)


X_, Y_, Z_ = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))

# ----------------------------------------------------------------------------
# 馬身
# ----------------------------------------------------------------------------
P = part('Horse', group='Body', wfn=horse_w)
add_mesh(P, load('horse'), 'skin_horse', tint=(0.30, 0.41, 0.52) if YAN else (1, 1, 1))
for s in (1, -1):
    sphere(P, (s * H.EYE[0], H.EYE[1], H.EYE[2]), H.EYE_R - 0.0012, 'h_eye', seg=14, rings=8)

# ----------------------------------------------------------------------------
# 鬃 / 額毛 / 尾: 一綹一綹的毛束
# ----------------------------------------------------------------------------
P = part('Mane', group='Body', wfn=horse_w)
random.seed(23)
NL = (J['poll'] - J['neck0']).length
NM = 170
for k in range(NM):
    t = 0.06 + 0.93 * (k + random.uniform(-0.3, 0.3)) / NM
    c = NECK_B + NECK_D * (t * NL) + NECK_UP * 0.05
    side = 1 if k % 3 else -1
    ln = random.uniform(0.75, 1.0) * (0.55 + 0.45 * sin(pi * t))
    angs = [0, 9, 20, 20 + 15 * ln, 20 + 27 * ln]                          # 短鬃, 順著頸脊倒向兩側
    if YAN:                                                                # 燕馬不剪鬃: 長鬃披到頸側, 大半倒向左邊
        side = 1 if k % 4 else -1
        ln = random.uniform(0.70, 1.0) * (0.60 + 0.40 * sin(pi * t))
        angs = [0, 12, 30, 30 + 48 * ln, 30 + 92 * ln] if side > 0 else [0, 9, 20, 20 + 24 * ln, 20 + 44 * ln]
    pts, nr = surf(c, [NECK_UP * cos(radians(a)) + X_ * side * sin(radians(a)) for a in angs], 0.010)
    sway = random.uniform(-0.03, 0.03)
    pts = [q + NECK_D * (sway * i / 4) + n * (0.014 * (i == 1) + 0.008 * (i == 0)) for i, (q, n) in enumerate(zip(pts, nr))]
    tube(P, pts, [(0.0030, 0.012), (0.0034, 0.015), (0.0032, 0.014), (0.0026, 0.010), (0.0012, 0.002)], 'hair', seg=4, normals=nr)
for k in range(22):                                                       # 額毛
    a = radians(-38 + 76 * k / 21 + random.uniform(-4, 4))
    ln = random.uniform(0.15, 0.27) if YAN else random.uniform(0.09, 0.17)
    pts = []
    for i in range(5):
        q, n = surf(hp(-0.020 + ln * i / 4, 0.02), [HF * cos(a) + X_ * sin(a)], 0.008 + 0.004 * (k % 2))
        pts.append(q[0])
    tube(P, pts, [(0.003, 0.012), (0.0035, 0.014), (0.003, 0.012), (0.0025, 0.008), (0.001, 0.002)], 'hair', seg=4)

P = part('Tail', group='Body', wfn=tail_w)
D = J['dock']
tube(P, [D + Vector((0, -0.04, 0.01)), D + Vector((0, 0.035, -0.02)), D + Vector((0, 0.085, -0.10)), TAILM + Vector((0, -0.01, 0.0))],
     [0.046, 0.046, 0.042, 0.034], 'hair', seg=10)
tcore = []
for i in range(9):
    t = i / 8
    tcore.append(Vector((0, D.y + 0.015 + 0.135 * sin(min(1.0, t * 2.4) * pi / 2) - 0.02 * t * t, D.z - 0.02 - (D.z - 0.46) * t)))
tube(P, tcore, [0.030, 0.040, 0.046, 0.048, 0.046, 0.042, 0.034, 0.022, 0.006], 'hair', seg=10)
for k in range(150):
    a = random.uniform(0, 2 * pi)
    rr = random.uniform(0.45, 1.0)
    ox, oy = cos(a) * rr, sin(a) * rr
    L_ = random.uniform(0.78, 1.06)
    path = []
    for i in range(9):
        t = i / 8
        z = D.z - 0.02 - (D.z - 0.36) * L_ * t
        y = D.y + 0.015 + 0.135 * sin(min(1.0, t * 2.4) * pi / 2) + oy * (0.022 + 0.052 * t) - 0.02 * t * t
        x = ox * (0.024 + 0.060 * sin(pi * min(1.0, t * 1.2)) * (0.6 + 0.4 * t))
        path.append(Vector((x + 0.005 * sin(t * 9 + k), y + 0.004 * sin(t * 7 + 2 * k), z)))
    tube(P, path, [0.007, 0.009, 0.010, 0.010, 0.009, 0.008, 0.006, 0.004, 0.0015], 'hair', seg=4)

# ----------------------------------------------------------------------------
# 鞍轡 (貼著馬身的皮帶, 用同一套權重蒙皮)
# ----------------------------------------------------------------------------
if not SADDLED:
    P = part('Harness', group='Gear', wfn=horse_w)
    # 鞍墊 (氈)
    NY, NT_ = 15, 25
    grid = []
    for y in [-0.335 + 0.55 * i / (NY - 1) for i in range(NY)]:
        q, n = surf((0, y, 1.08), [Vector((sin(radians(-66 + 132 * j / (NT_ - 1))), 0, cos(radians(-66 + 132 * j / (NT_ - 1))))) for j in range(NT_)], 0.013)
        grid.append(q)


    def S_pad(u, v):
        fu, fv = min(max(u, 0.0), 1.0) * (NY - 1), min(max(v, 0.0), 1.0) * (NT_ - 1)
        i, j = min(int(fu), NY - 2), min(int(fv), NT_ - 2)
        a, b = fu - i, fv - j
        return (grid[i][j] * (1 - a) * (1 - b) + grid[i + 1][j] * a * (1 - b) + grid[i][j + 1] * (1 - a) * b + grid[i + 1][j + 1] * a * b)


    sheet(P, S_pad, (NY - 1) * 2, (NT_ - 1) * 2, 'pad')
    rim = [S_pad(0, k / 24) for k in range(25)] + [S_pad(k / 14, 1) for k in range(1, 15)] + [S_pad(1, 1 - k / 24) for k in range(1, 25)] + [S_pad(1 - k / 14, 0) for k in range(1, 14)]
    tube(P, rim, 0.0085, 'pad', seg=6, closed=True)
    # 肚帶 (壓在鞍墊前段繞腹一圈) 與鞍墊後段的帶子
    g = ring((0, -0.235, 1.10), X_, Z_, 0, 360, 73, 0.019)
    strap(P, (g[0][:-1], g[1][:-1]), 0.052, closed=True)
    buckle(P, g[0][66] - g[1][66] * 0.004, g[1][66], Z_)
    buckle(P, g[0][42] - g[1][42] * 0.004, g[1][42], Z_)
    g2 = ring((0, 0.115, 1.10), X_, Z_, -14, 194, 49, 0.019)
    strap(P, g2, 0.036)
    # 胸帶: 由兩肩的環繞過前胸, 中央略低
    BRC = Vector((0, -0.455, 1.055))
    e1 = Vector((0, -cos(radians(15)), -sin(radians(15))))
    br = ring(BRC, e1, X_, -90, 90, 49)
    strap(P, br, 0.045)
    o_ring(P, br[0][24], br[1][24])
    # 頸帶: 由兩肩的環跨過鬐甲前
    nk = ring(BRC, (Vector((0, -0.335, 1.43)) - BRC).normalized(), X_, -90, 90, 41)
    strap(P, nk, 0.034)
    # 腹下: 胸帶中央穿過兩前肢之間接到肚帶
    bl = [surf((0, y, 0.95), [-Z_], 0.006) for y in (-0.64, -0.56, -0.48, -0.40, -0.32, -0.245)]
    strap(P, ([br[0][24]] + [q[0][0] for q in bl], [br[1][24]] + [q[1][0] for q in bl]), 0.030)
    # 側帶: 由肩上的環沿脅拉到臀側的環; 鞧帶繞過臀後; 尻帶跨過臀上
    SY = [-0.455, -0.38, -0.31, -0.235, -0.15, -0.06, 0.03, 0.115, 0.20, 0.28, 0.36, 0.44]
    for s in (1, -1):
        sd = [surf((0, y, 1.055 - 0.07 * (y + 0.455) / 0.895), [X_ * s], 0.006) for y in SY]
        strap(P, ([q[0][0] for q in sd], [q[1][0] for q in sd]), 0.036)
        for i in (0, 3, 7, 11):
            o_ring(P, sd[i][0][0], sd[i][1][0])
        buckle(P, sd[5][0][0], sd[5][1][0], Y_)
    bc = ring((0, 0.44, 0.985), Y_, X_, -90, 90, 49)
    strap(P, bc, 0.042)
    hp_ = ring((0, 0.44, 0.985), Z_, X_, -90, 90, 37)
    strap(P, hp_, 0.032)
    buckle(P, hp_[0][8], hp_[1][8], Z_)
    buckle(P, hp_[0][28], hp_[1][28], Z_)
    sp = [surf((0, y, 1.10), [Z_], 0.006) for y in [0.215 + 0.47 * i / 9 for i in range(10)]]      # 脊上的帶子: 鞍墊 -> 尾根
    strap(P, ([q[0][0] for q in sp], [q[1][0] for q in sp]), 0.028)

else:
    P = part('Tack', group='Gear', wfn=horse_w)
BL = 0.0125 if ARMORED else 0.005              # 轡頭皮帶離馬臉的高度 (披甲時壓在面簾外)

# 轡頭 (位置用頭部局部座標: 沿頭軸 s, 0 = 項, 0.6 = 鼻端)
nb = ring(hp(0.365, 0.010), HF, X_, -180, 180, 41, BL)                                           # 鼻帶
strap(P, (nb[0][:-1], nb[1][:-1]), 0.024, closed=True)
bb = ring(hp(0.085, 0.0), HF, X_, -62, 62, 21, BL)                                               # 額帶
strap(P, bb, 0.022)
cr = ring(hp(-0.030, 0.010), (HF - HD * 0.55).normalized(), X_, -92, 92, 25, BL)                                            # 項帶 (耳後)
strap(P, cr, 0.024)
BIT = {}
for s in (1, -1):
    ss = (0.005, 0.045, 0.085, 0.14, 0.21, 0.28, 0.35, 0.405)
    ck = [surf(hp(t, (0.045 - 0.42 * t) if t < 0.2 else (-0.039 - 0.02 * (t - 0.2))), [X_ * s], BL) for t in ss]
    strap(P, ([q[0][0] for q in ck], [q[1][0] for q in ck]), 0.020)                                 # 頰帶
    o_ring(P, ck[2][0][0], ck[2][1][0], 0.013, 0.004)
    o_ring(P, ck[5][0][0], ck[5][1][0], 0.013, 0.004)
    BIT[s] = ck[-1][0][0] + HD * 0.016
    o_ring(P, BIT[s], ck[-1][1][0], 0.030, 0.0055)                                                  # 銜環
fr = surf(hp(0.150, 0.0), [HF], BL)                                                              # 當盧 (額上的銅飾)
strap(P, ([bb[0][10], fr[0][0], nb[0][20]], [bb[1][10], fr[1][0], nb[1][20]]), 0.018)
MF = frame(fr[0][0] + fr[1][0] * 0.004, fr[1][0])
loft(P, [(0, 0, 0, 0.034, 0.034), (0, 0, 0.006, 0.032, 0.032), (0, 0, 0.012, 0.016, 0.016), (0, 0, 0.014, 0.004, 0.004)], 'bronze', seg=14, M=MF)

if not SADDLED:
    # 轡繩: 銜環 -> 衡上的環 (衡在鬐甲前的頸根上方; 位置與 build_chariot.py 的 YOKE_* / HORSE_Y 一致)
    P = part('Reins', group='Gear', wfn=rein_w)
    YOKE = Vector((0, -0.40, 1.615))
    for s in (1, -1):
        a = BIT[s] + X_ * (s * 0.012)
        b = YOKE + Vector((s * 0.115, 0, 0))
        pts = []
        for i in range(17):
            t = i / 16
            q = a.lerp(b, t)
            q.x = s * (abs(a.x) + (0.150 - abs(a.x)) * sin(pi * t) * (1 - t) + (0.115 - abs(a.x)) * t)
            q.z -= 0.09 * 4 * t * (1 - t)
            pts.append(q)
        tube(P, pts, [(0.0030, 0.0075)] * 17, 'h_leather', seg=4, up=(0, 0, 1))

else:
    exec(open(os.path.join(OUT_DIR, 'horse_barding.py'), encoding='utf-8').read())
    if YAN:
        exec(open(os.path.join(OUT_DIR, 'horse_yan.py'), encoding='utf-8').read())

# ----------------------------------------------------------------------------
# 骨架 / 動作
# ----------------------------------------------------------------------------
build_rig('HorseArmored' if ARMORED else 'HorseYan' if YAN else 'HorseRiding' if RIDING else 'Horse')
core.arm.animation_data_create()


def smooth(t):
    return t * t * (3 - 2 * t)


def gait(phase, starts, duty, af, ab, flex_k, bob, pitch):
    """starts: 四肢著地的相位 (LH, RH, LF, RF); duty: 著地佔一步的比例; af/ab: 前後擺幅 (度)"""
    p = {}
    for (kind, sfx), st in zip((('h', '.L'), ('h', '.R'), ('f', '.L'), ('f', '.R')), starts):
        q = (phase - st) % 1.0
        if q < duty:
            u = q / duty
            th = -af + (af + ab) * u
            fl, sink = 0.0, sin(pi * u)
        else:
            u = (q - duty) / (1 - duty)
            th = ab - (af + ab) * smooth(u)
            fl, sink = sin(pi * u) ** 0.8 * flex_k, 0.0
        if kind == 'f':
            p['f_upper' + sfx] = Rx(th)
            p['f_fore' + sfx] = Rx(-34 * fl)
            p['f_cannon' + sfx] = Rx(92 * fl)
            p['f_pastern' + sfx] = Rx(42 * fl - 16 * sink)
        else:
            p['h_thigh' + sfx] = Rx(th * 0.9)
            p['h_gaskin' + sfx] = Rx(34 * fl)
            p['h_cannon' + sfx] = Rx(-66 * fl)
            p['h_pastern' + sfx] = Rx(40 * fl - 16 * sink)
    w = 2 * pi * phase
    p['body'] = Rx(pitch * sin(w - 0.9))
    p['body_loc'] = Vector((0, 0, -bob * (0.55 + 0.45 * cos(w * (2 if pitch < 2 else 1) - 2.2))))
    p['neck1'] = Rx(-pitch * 1.2 * sin(w - 0.9) + (10 if pitch > 2 else 0))
    p['neck2'] = Rx(-pitch * 0.6 * sin(w - 1.3))
    p['head'] = Rx(-pitch * 0.5 * sin(w - 1.8) - (8 if pitch > 2 else 0))
    p['tail1'] = Rx((38 if pitch > 2 else 6) + 6 * sin(w))
    p['tail2'] = Rx((16 if pitch > 2 else 2) + 8 * sin(w - 1.0))
    return p


def grounded(keys):
    """依每格實際的蹄位調整身體高度: 蹄不穿地; 懸空太多時把身體放低 (最多 6 公分)"""
    for fr, pose in keys:
        apply_pose(pose)
        bpy.context.view_layer.update()
        mz = min(core.arm.pose.bones[n + sfx].tail.z for n in ('f_pastern', 'h_pastern') for sfx in ('.L', '.R'))
        pose['body_loc'] = Vector(pose.get('body_loc', (0, 0, 0))) + Vector((0, 0, max(-mz, -0.06)))
    return keys


make_action('Idle', [(1, {'body_loc': Vector((0, 0, 0))})])
make_action('Walk', grounded([(1 + 2 * k, gait(k / 16, (0.0, 0.5, 0.25, 0.75), 0.62, 15, 15, 0.42, 0.012, 1.0)) for k in range(17)]))
make_action('Gallop', grounded([(1 + k, gait(k / 16, (0.0, 0.10, 0.36, 0.50), 0.27, 31, 27, 1.0, 0.085, 4.5)) for k in range(17)]))
core.arm.animation_data.action = bpy.data.actions['Idle']
scene.frame_start, scene.frame_end = 1, 33
scene.frame_set(1)


def shade_horse():
    shade('skin_horse', var=0.10, nscale=14, bump=0.22, bscale=1100, rvar=0.10, ao=0.6, dirt=0.12, mud=0.25, stretch=(1.0, 0.22, 1.0))
    shade('h_leather', var=0.30, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.6, edge=((0.22, 0.12, 0.06), 0.5))
    shade('pad', var=0.22, nscale=25, bump=1.0, bscale=900, rvar=0.03, dirt=0.40, ao=0.6, weave=200)
    shade('h_eye', var=0.0, nscale=10, bump=0.0, bscale=10, rvar=0.0)
    if SADDLED:
        shade_barding()
    if YAN:
        shade_yan_horse()


if ARMORED:
    core.BAKE_ALT = ('Mane',)                   # 鬃毛被頸甲蓋住: 披甲馬不帶鬃, 烘甲的時候也不讓它留下陰影
    set_atlas({
        'Horse': (4096, ('Horse', 'Mane', 'Tail')),          # 馬身貼圖和 horse.gltf 共用
        'HorseArmor': (4096, ('Chamfron', 'Crinet', 'Peytral', 'Crupper')),
        'HorseSaddle': (2048, ('Tack', 'Saddle', 'Reins', 'WrapTail')),
    }, heads=False)
elif YAN:
    set_atlas({
        'HorseYan': (4096, ('Horse', 'Mane', 'Tail')),       # 深色馬身, 自己一張貼圖
        'HorseYanTack': (2048, ('Tack', 'Saddle', 'Reins', 'WrapTail', 'YanTack', 'YanTailTie', 'YanPack', 'Stirrup')),
    }, heads=False)
elif RIDING:
    set_atlas({
        'Horse': (4096, ('Horse', 'Mane', 'Tail')),          # 馬身貼圖和 horse.gltf 共用
        'HorseRide': (2048, ('Tack', 'Saddle', 'Reins', 'WrapTail')),
    }, heads=False)
else:
    set_atlas({
        'Horse': (4096, ('Horse', 'Mane', 'Tail')),
        'HorseTack': (2048, ('Harness', 'Reins')),
    }, heads=False)


def hide_mane():
    bpy.data.objects['Mane'].hide_viewport = bpy.data.objects['Mane'].hide_render = True


if __name__ == '__main__':
    if ARMORED:
        finish('horse_armored', ('Mane',), [], export_heads=False, shade_extra=shade_horse, cached=('Horse',), pre_save=hide_mane)
    elif YAN:
        finish('horse_yan', (), [], export_heads=False, shade_extra=shade_horse)
    elif RIDING:
        finish('horse_riding', (), [], export_heads=False, shade_extra=shade_horse, cached=('Horse',))
    else:
        finish('horse', (), [], export_heads=False, shade_extra=shade_horse)
