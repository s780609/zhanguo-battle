"""
戰國初期 魏武卒 重裝步兵 —— 寫實版: 程序化建模 + 骨架 + 蒙皮
執行:  blender -b -P build_wei_wuzu.py      或      python build_wei_wuzu.py (pip 的 bpy)
需要同資料夾的 soldier_core.py、dims.py 與 organic/*.npz (由 build_organic.py 雕出的臉、手、靴等有機部位)。
輸出: wei_wuzu.blend (含程序化材質) / wei_wuzu.gltf (烘好的貼圖) / heads/ / weapons/
"""
import soldier_core as core
from soldier_core import *
from soldier_core import _finish, _ac


def pose_ready():
    """三視圖的站姿: 左手持戈拄地, 右手提弩"""
    p = base_stance()
    arm_pose(p, 1, (0.26, 0.12, -1.0), (0.42, -0.85, 0.22), (0, 0, 1))
    b = fk(p)['prop.L'].to_3x3() @ Vector((0, 0, 1))
    p_world(p, 'prop.L', Rz(-math.degrees(math.atan2(b.y, b.x))))       # 援(刃)朝角色左側
    arm_pose(p, -1, (-0.36, -0.03, -1.0), (-0.24, -0.20, -1.0), (-0.30, -0.80, -0.52))
    return p


READY = pose_ready()
GE_BUTT = (fk(READY)['hand.L'] @ G_L).z        # 握點離地高度 -> 握點以下的柄長, 讓鐏剛好拄地

# ----------------------------------------------------------------------------
# 軀幹 (三屬之甲: 上身甲)
# ----------------------------------------------------------------------------
P = part('Torso_Chest', 'chest')
P.soft = torso_w                    # 身甲依高度在 hips / spine / chest 之間漸變, 彎腰扭腰時不會裂開
shoulder_cloth(P, 'cloth')                                         # 深衣: 肩與上胸的麻布
loft(P, rings_of(TORSO, 4, 6, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 22, 4, 6, 2, axis_z)                    # 胸甲 (上緣平直)
loop = [torso_at(k / 72, 1.357, 0.0125) for k in range(72)]
bound_strap(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], 0.018, 0.007, closed=True)   # 甲上緣包邊
# 交領右衽: 領緣貼著頸子繞到前面, 斜斜往下在胸口交疊成 V 字 (左襟壓右襟); 軟布捲邊、不車線, 內層露出一線中衣
collar(P)
shoulder_straps(P)                                                 # 肩帶: 前後身甲以皮帶和銅扣相連

P = part('Torso_Abdomen', 'spine')
P.soft = torso_w
loft(P, [(0, -0.007, 1.250, 0.180, 0.134)] + rings_of(TORSO, 6, 10, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 22, 6, 9, 3, axis_z)

# 箭箙背帶: 右肩 -> 左腰, 繞背一圈
P = part('Quiver_Strap', 'chest', 'Gear')
P.soft = torso_w                    # 背帶貼著身甲, 跟著一起動
pts, nrms = [], []


def _strap(u, z):
    q = torso_at(u, z, 0.013)
    pts.append(q)
    nrms.append(Vector((q.x, q.y, 0)).normalized())


for i in range(17):
    t = i / 16
    _strap(0.645 + 0.355 * t, 1.415 - 0.325 * t)
for i in range(1, 17):
    t = i / 16
    _strap(0.375 * t, 1.09 + 0.325 * t)
pts.append(Vector((-0.118, 0.012, 1.458))); nrms.append(Vector((-0.45, 0, 1)).normalized())
bound_strap(P, pts, nrms, 0.034, 0.006, 'leather', closed=True)
q = torso_at(0.80, 1.415 - 0.325 * (0.155 / 0.355), 0.018)
box(P, (0, 0, 0), (0.044, 0.008, 0.034), 'bronze', M=T(q) @ Rz(math.degrees(math.atan2(q.y, q.x)) + 90, 4) @ Ry(-38, 4))   # 帶扣

# ----------------------------------------------------------------------------
# 頭 / 眼 / 鬚眉 / 兜鍪
# ----------------------------------------------------------------------------
build_heads()

# 兜鍪原本以 1.15 倍的頭設計, 用 HM 縮放對到寫實頭型
HM = T(HC + Vector((0, 0, 0.006))) @ Matrix.Scale(HEAD_S / 1.15, 4) @ T(0, 0, -1.602)
P = part('Helmet', 'head')
HY = 0.004
loft(P, [(0, HY, 1.640, 0.100, 0.116), (0, HY, 1.680, 0.099, 0.114), (0, HY, 1.715, 0.089, 0.103),
         (0, HY, 1.745, 0.068, 0.078), (0, HY, 1.762, 0.038, 0.044), (0, HY, 1.770, 0.012, 0.014)],
     'helm', seg=40, caps=(False, True), M=HM)
loft(P, [(0, HY, 1.632, 0.1020, 0.1180), (0, HY, 1.635, 0.1040, 0.1200), (0, HY, 1.647, 0.1040, 0.1200), (0, HY, 1.650, 0.1015, 0.1175)],
     'bronze', seg=40, M=HM, caps=(False, False))                                                    # 盔緣
tube(P, [(0, HY - 0.118, 1.652), (0, HY - 0.110, 1.690), (0, HY - 0.093, 1.728), (0, HY - 0.062, 1.756), (0, HY, 1.772),
         (0, HY + 0.062, 1.756), (0, HY + 0.093, 1.728), (0, HY + 0.110, 1.690), (0, HY + 0.118, 1.652)],
     [(0.004, 0.011)] * 9, 'bronze', seg=8, up=(0, -1, 0), M=HM)                                     # 盔脊
rivets(P, [(0.101 * cos(a), HY + 0.116 * sin(a), 1.672) for a in [radians(18 + 36 * k) for k in range(10)]], 0.005, 'bronze', HM)
rivets(P, [(0.074 * cos(a), HY + 0.085 * sin(a), 1.738) for a in [radians(36 * k) for k in range(10) if k not in (2, 7)]], 0.0045, 'bronze', HM)
loft(P, [(0, HY, 1.640, 0.102, 0.118), (0, HY, 1.572, 0.106, 0.121)], 'helm', seg=32, a0=radians(-32), a1=radians(212), M=HM)
for s, a0, a1 in ((1, -54, -8), (-1, 188, 234)):                                                     # 護頰
    loft(P, [(0, HY, 1.640, 0.1025, 0.1185), (0, HY, 1.56, 0.102, 0.116), (0, HY, 1.515, 0.096, 0.109), (0, HY, 1.497, 0.089, 0.101)],
         'helm', seg=8, a0=radians(a0), a1=radians(a1), M=HM)
    loft(P, [(0, HY, 1.500, 0.0915, 0.1035), (0, HY, 1.490, 0.089, 0.101)], 'bronze', seg=8, a0=radians(a0), a1=radians(a1), smooth=False, M=HM)
loft(P, [(0, HY + 0.004, 1.600, 0.1035, 0.1195), (0, HY + 0.006, 1.560, 0.108, 0.123), (0, HY + 0.010, 1.505, 0.121, 0.136),
         (0, HY + 0.014, 1.470, 0.135, 0.149)], 'helm', seg=32, a0=radians(-20), a1=radians(200), M=HM)        # 銅護頸
tube(P, [(0.136 * cos(a), HY + 0.014 + 0.150 * sin(a), 1.470) for a in [radians(-20 + 220 * k / 32) for k in range(33)]],
     0.0042, 'bronze', seg=6, M=HM)
rivets(P, [(0.1225 * cos(a), HY + 0.010 + 0.1375 * sin(a), 1.505) for a in [radians(-12 + 204 * k / 11) for k in range(12)]], 0.0042, 'bronze', HM)
loft(P, [(0, HY, 1.765, 0.016, 0.016), (0, HY, 1.790, 0.011, 0.011), (0, HY, 1.800, 0.017, 0.017), (0, HY, 1.806, 0.012, 0.012)],
     'bronze', seg=14, M=HM)
chin = [(0.070, -0.012, -0.030), (0.064, -0.026, -0.062), (0.050, -0.044, -0.094), (0.030, -0.058, -0.115), (0.0, -0.064, -0.123)]
chin = chin + [(-x, y, z) for x, y, z in chin[-2::-1]]
cn = [Vector((x * 1.2, y * 0.6, z + 0.03)).normalized() for x, y, z in chin]
ribbon(P, [HL(*q) + n * 0.003 for q, n in zip(chin, cn)], cn, 0.011, 0.0035, 'leather_dark')      # 盔帶
for sx_ in (1, -1):
    sphere(P, HL(sx_ * 0.072, -0.012, -0.030), 0.0055, 'bronze', seg=8, rings=4)
tube(P, [(0.1005 * cos(a), HY, 1.652 + 0.120 * sin(a)) for a in [pi * k / 16 for k in range(17)]],
     [(0.003, 0.007)] * 17, 'bronze', seg=6, up=(1, 0, 0), M=HM)                                    # 橫向盔脊
P = part('Plume', 'plume')                                                                           # 馬尾纓
for k in range(80):
    ox, oy = random.gauss(0, 0.016), random.gauss(0, 0.009)
    Lk = random.uniform(0.75, 1.15)
    path = [(ox * 0.15, HY + oy * 0.2, 1.800), (ox * 0.5, HY + 0.006 + oy, 1.800 + 0.07 * Lk), (ox, HY + 0.045 + oy, 1.800 + 0.125 * Lk),
            (ox * 1.3, HY + 0.10 + oy, 1.800 + 0.135 * Lk), (ox * 1.5, HY + 0.155 + oy, 1.800 + 0.10 * Lk),
            (ox * 1.7, HY + 0.195 + oy, 1.800 + 0.03 * Lk), (ox * 1.9, HY + 0.215 + oy * 2, 1.800 - 0.07 * Lk)]
    tube(P, path, [0.0045, 0.0050, 0.0050, 0.0045, 0.0040, 0.0030, 0.0008], 'plume', seg=5, M=HM)

# ----------------------------------------------------------------------------
# 腰帶 / 骨盆 / 前後甲裙片
# ----------------------------------------------------------------------------
P = part('Hips_Belt', 'hips')
loft(P, [(0, 0, 1.0, 0.165, 0.120), (0, 0, 0.87, 0.165, 0.118), (0, 0, 0.80, 0.10, 0.085), (0, 0, 0.78, 0.045, 0.045)],
     'trousers', seg=24, n=NT)


def S_sash(u, v):
    z = 0.972 + 0.075 * v
    rx, ry = 0.184, 0.142
    th = 2 * pi * u
    k = 1 + 0.012 * sin(z * 260 + 3 * sin(th * 3)) + 0.006 * sin(th * 23)        # 橫向纏繞皺褶
    x, y = se(th, rx * k, ry * k, NT)
    return Vector((x, y, z))


sheet(P, S_sash, 72, 14, 'sash', closed_u=True, thick=-0.004)
band(P, (0, 0), 0.997, 1.027, 0.192, 0.150, 'leather', seg=48, n=NT)
box(P, (0, -0.154, 1.012), (0.050, 0.010, 0.040), 'bronze')                                          # 帶扣
box(P, (0, -0.160, 1.012), (0.024, 0.006, 0.018), 'patina')
tube(P, [(-0.030, -0.1585, 1.012), (0.020, -0.160, 1.012), (0.052, -0.158, 1.012), (0.064, -0.153, 1.014), (0.060, -0.150, 1.018)],
     [(0.004, 0.008), (0.004, 0.007), (0.0035, 0.005), (0.003, 0.004), (0.003, 0.003)], 'bronze', seg=8, up=(0, -1, 0))   # 帶鉤
for k in range(26):
    fr = k / 26
    if abs(fr - 0.75) < 0.06 or abs(fr - 0.855) < 0.03:
        continue
    x, y = se_arc(fr, 0.1925, 0.1505, NT)
    sphere(P, (x, y, 1.012), 0.0048, 'bronze', seg=8, rings=4)
for z in (1.0015, 1.0225):
    loop = [Vector((*se_arc(k / 96, 0.1922, 0.1502, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
kx, ky = se_arc(0.83, 0.198, 0.156, NT)
sphere(P, (kx, ky, 0.992), 0.022, 'sash', seg=14, rings=8, scale=(1.0, 0.8, 0.85))                  # 絲帶結
MP = T(0.115, -0.150, 0.955) @ Rz(24, 4)                                                             # 腰包
box(P, (0, 0, 0), (0.072, 0.034, 0.082), 'leather', M=MP, taper=0.88)
box(P, (0, -0.003, 0.028), (0.076, 0.038, 0.034), 'leather_dark', M=MP)
box(P, (0, -0.022, 0.016), (0.012, 0.006, 0.012), 'bronze', M=MP)



for nm, bn, uc, a_c in (('Flap_Front', 'flap_front', 0.75, -pi / 2), ('Flap_Back', 'flap_back', 0.25, pi / 2)):
    P = part(nm, bn)
    prof = [(0.992, 0.176, 0.134, 0.0), (0.800, 0.200, 0.160, -0.004), (0.640, 0.213, 0.175, -0.006)]
    loft(P, [(0, cy, z, rx + 0.011, ry + 0.011) for (z, rx, ry, cy) in prof], 'lacing', seg=10, n=NT, a0=a_c - 0.40, a1=a_c + 0.40)
    lamellar(P, prof_surface(prof, NT, 0.013), uc - 0.075, uc + 0.075, 4, 0, 2, 5, axis_z)
    sheet(P, hem_surface(a_c - 0.55, a_c + 0.55, 0.97, 0.445, 3.0 + a_c, 0.022), 28, 22, 'cloth', thick=-0.003,
          band=(0.885, 1.0, 'trim'), pat=hem_pat(a_c - 0.55, a_c + 0.55, 0.885))
    Sb = prof_surface(prof, NT, 0.0235)                                   # 甲片外緣的皮革包邊
    for path in ([(uc - 0.0795, 0.04 + 1.96 * k / 14) for k in range(15)], [(uc + 0.0795, 0.04 + 1.96 * k / 14) for k in range(15)],
                 [(uc - 0.0795 + 0.159 * k / 8, 2.0) for k in range(9)]):
        pts = [Sb(u, v) for u, v in path]
        bound_strap(P, pts, [(q - axis_z(q)).normalized() for q in pts], 0.015, 0.006)

# ----------------------------------------------------------------------------
# 左右對稱部位
# ----------------------------------------------------------------------------
BOOT, BRACER = load('boot'), load('bracer')
_bc = BOOT['v'][BOOT['f']].mean(axis=1)
TROUSER_R = [(0.96, 0.086, 0.0, 0.03), (0.80, 0.088, 0.0, 0.045), (0.62, 0.078, -0.004, 0.05), (0.50, 0.069, -0.008, 0.06),
             (0.445, 0.074, -0.004, 0.10), (0.415, 0.071, 0.002, 0.10), (0.392, 0.050, 0.006, 0.04), (0.37, 0.046, 0.006, 0.0)]


def build_side(s):
    sfx = '.L' if s > 0 else '.R'
    mir = s < 0
    mx = MX(s)
    A = mx @ T(0, 0, AZ) @ Ry(90, 4)       # 手臂座標: local z = 沿手臂向外, local x = 向下, local y = 世界 y
    aw, lw = arm_w(sfx), leg_w(sfx)

    # --- 上臂: 皮膚 + 麻布袖 (有厚度、有皺褶) ---
    P = part('UpperArm' + sfx, wfn=aw)
    add_mesh(P, ARM, 'skin', fmask=_ac[:, 0] < EL, mirror=mir)
    x0, x1 = SH - 0.065, EL - 0.040

    def S_sleeve(u, v):
        th = 2 * pi * u
        x = x0 + (x1 - x0) * v
        r = 0.057 + 0.006 * v * v
        k = 1 + (0.035 + 0.03 * v) * folds(th, x * 2, 4, 1.3 * s) + 0.02 * sin(x * 75 + 2 * sin(th * 2)) * (1 - v)
        return mx @ Vector((x + 0.006 * v * sin(th * 3 + s), r * k * sin(th) * 1.02, AZ - 0.004 - r * k * cos(th)))
    sheet(P, S_sleeve, 40, 22, 'cloth', closed_u=True, thick=0.0035 * s,
          band=(0.84, 1.0, 'trim'), pat=lambda u, v: (u * 0.37, (v - 0.84) / 0.16))

    # --- 披膊 (肩甲) ---
    P = part('Pauldron' + sfx, 'pauldron' + sfx)
    z0, z1 = SH - 0.030, SH + 0.215

    def S_p(u, v):
        t = radians(76 + 208 * u)
        r = 0.071 + 0.007 * v
        return A @ Vector((r * cos(t), r * sin(t) * 1.04, z0 + (z1 - z0) * v))
    loft(P, [(0, 0, z0, 0.069, 0.072), (0, 0, z1, 0.076, 0.079)], 'lacing', seg=18, M=A, a0=radians(76), a1=radians(284))
    lamellar(P, S_p, 0, 1, 6, 0, 1, 4, lambda c: Vector((c.x, 0, AZ)))
    def S_pe(u, v):
        t = radians(76 + 208 * u)
        r = 0.0815 + 0.007 * v
        return A @ Vector((r * cos(t), r * sin(t) * 1.04, z0 + (z1 - z0) * v))
    for path in ([(0.0, 0.97 * k / 12) for k in range(13)], [(1.0, 0.97 * k / 12) for k in range(13)], [(k / 16, 0.0) for k in range(17)]):
        pts = [S_pe(u, v) for u, v in path]
        bound_strap(P, pts, [(q - Vector((q.x, 0, AZ))).normalized() for q in pts], 0.014, 0.005)
    loft(P, [(0, 0, z1 - 0.006, 0.0805, 0.0835), (0, 0, z1 + 0.030, 0.0830, 0.0860)], 'patina', seg=18, M=A,
         a0=radians(76), a1=radians(284), smooth=False)                                              # 青綠包邊
    rivets(P, [A @ Vector((0.0845 * cos(radians(a)), 0.0875 * sin(radians(a)), z1 + 0.012)) for a in range(92, 272, 22)], 0.0045, 'bronze')

    # --- 前臂: 皮膚 + 護臂 ---
    P = part('Forearm' + sfx, wfn=aw)
    add_mesh(P, ARM, 'skin', fmask=_ac[:, 0] >= EL, mirror=mir)
    add_mesh(P, BRACER, 'scabbard', mats=['scabbard', 'leather_dark'], mirror=mir)

    build_hands(s)

    # --- 褲 (大腿 / 小腿, 膝蓋處同一圈頂點 -> 彎曲連續) ---
    def S_trouser(z_a, z_b):
        def S(u, v):
            th = 2 * pi * u
            z = z_a + (z_b - z_a) * v
            r, cy, amp = lerp_tab(TROUSER_R, z)
            k = 1 + amp * folds(th, z, 5, 2.0 * s) + 0.018 * sin(z * 85 + 3 * sin(th * 2 + s)) * sstep(0.60, 0.50, z)
            return mx @ Vector((HIPX + r * k * cos(th), cy + r * 1.05 * k * sin(th), z))
        return S
    sheet(part('Thigh' + sfx, wfn=lw), S_trouser(0.96, KNEEZ), 36, 40, 'trousers', closed_u=True)
    P = part('Shin' + sfx, wfn=lw)
    sheet(P, S_trouser(KNEEZ, 0.37), 36, 22, 'trousers', closed_u=True)
    add_mesh(P, BOOT, 'leather', mats=['leather', 'leather_dark'], fmask=_bc[:, 2] >= 0.115, mirror=mir)     # 靴筒 (脛繳)
    add_mesh(part('Foot' + sfx, wfn=lw), BOOT, 'leather', mats=['leather', 'leather_dark'], fmask=_bc[:, 2] < 0.115, mirror=mir)

    # --- 髀褌 (大腿甲裙, 跟著 thigh 動) + 深衣下襬 ---
    P = part('Tasset' + sfx, 'tasset' + sfx)
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    u0, u1 = (-0.25, 0.25) if s > 0 else (0.25, 0.75)
    loft(P, [(0, cy, z, rx, ry) for (z, rx, ry, cy) in SKIRT], 'lacing', seg=22, n=NT, a0=a0, a1=a1)
    lamellar(P, prof_surface(SKIRT, NT), u0, u1, 12, 0, 2, 6, axis_z)
    loft(P, [(0, -0.008, 0.530, 0.2275, 0.1905), (0, -0.008, 0.512, 0.2285, 0.1915)], 'leather_dark', seg=22, n=NT, a0=a0, a1=a1, smooth=False)
    sheet(P, hem_surface(a0, a1, 0.62, 0.445, 1.7 * s), 56, 10, 'cloth', thick=-0.003,
          band=(0.70, 1.0, 'trim'), pat=hem_pat(a0, a1, 0.70))
    loop = [Vector((*se(a0 + (a1 - a0) * k / 60, 0.2282, 0.1912, NT), 0.521)) + Vector((0, -0.008, 0)) for k in range(61)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)


build_side(1)
build_side(-1)

for n_, (ln, dx, wid) in enumerate(((0.29, 0.030, 0.046), (0.22, -0.035, 0.040))):       # 絲帶垂下的兩條尾端
    def S_tail(u, v, ln=ln, dx=dx, wid=wid, n_=n_):
        z = 0.994 - ln * v
        rx, ry, cy = lerp_tab(SKIRT, min(z, 1.0))
        w = wid * (0.45 + 0.55 * sstep(0.0, 0.3, v))
        fr = 0.83 + (dx * v + (u - 0.5) * w) / 1.25
        off = 0.019 + 0.004 * sin(u * 8 + n_ * 2 + v * 5) + 0.005 * n_
        x, y = se_arc(fr, rx + off, ry + off, NT)
        return Vector((x, cy + y, z))
    sheet(part('Tasset.L'), S_tail, 6, 14, 'sash', thick=0.003)

# ----------------------------------------------------------------------------
# 裝備: 箭箙 / 劍 / 乾糧袋
# ----------------------------------------------------------------------------
P = part('Quiver', 'quiver', 'Gear')
QT, QB = BONES['quiver'][0], BONES['quiver'][1]
QL = (QT - QB).length
MQ = frame(QB, QT - QB, (1, 0, 0.4))
loft(P, [(0, 0, 0.0, 0.030, 0.026), (0, 0, 0.012, 0.046, 0.038), (0, 0, 0.03, 0.050, 0.041), (0, 0, QL - 0.03, 0.055, 0.045),
         (0, 0, QL, 0.058, 0.047), (0, 0, QL - 0.004, 0.053, 0.042), (0, 0, QL - 0.06, 0.050, 0.040)], 'leather', seg=28, M=MQ, caps=(True, True))
for z in (0.07, QL * 0.5, QL - 0.04):
    band(P, (0, 0), z - 0.011, z + 0.011, 0.0535 + 0.005 * z / QL, 0.044 + 0.004 * z / QL, 'leather_dark', M=MQ, seg=28)
for k in range(9):
    ang = 2 * pi * k / 9 + random.uniform(-0.3, 0.3)
    rr = random.uniform(0.010, 0.034)
    Ma = MQ @ T(rr * cos(ang), rr * 0.72 * sin(ang), 0.25) @ Rx(random.uniform(-3.5, 3.5), 4) @ Ry(random.uniform(-3.5, 3.5), 4)
    alen = QL - 0.25 + random.uniform(0.13, 0.20)
    loft(P, [(0, 0, 0, 0.0034, 0.0034), (0, 0, alen, 0.0034, 0.0034), (0, 0, alen + 0.006, 0.0042, 0.0042)], 'wood', seg=6, M=Ma)
    for q in range(3):
        Mf = Ma @ Rz(120 * q + 20 * k, 4)
        vs = [P.bm.verts.new(Mf @ Vector(c)) for c in ((0, 0.0034, alen - 0.105), (0, 0.016, alen - 0.085), (0, 0.016, alen - 0.020), (0, 0.0034, alen - 0.008))]
        _finish(P, [P.bm.faces.new(vs)], 'fletch', False)                                            # 箭羽

MS = sword_and_scabbard()

P = part('RationBag', 'bag', 'Gear')
ration_bag(P, Vector((-0.190, 0.172, 0.86)))

# ----------------------------------------------------------------------------
# 戰國長戈 (prop.L 骨) —— local z = 柄的前端方向, local y = 援(刃)方向
# ----------------------------------------------------------------------------
P = part('Ge_Halberd', 'prop.L', 'Weapons')
MG = T(G_L) @ Rx(90, 4)
TOP = 0.56
SR = GRIP_R - 0.001
loft(P, [(0, 0, -GE_BUTT + 0.06, SR, SR), (0, 0, TOP, SR - 0.001, SR - 0.001)], 'wood', seg=16, M=MG)
loft(P, [(0, 0, -GE_BUTT, 0.004, 0.004), (0, 0, -GE_BUTT + 0.05, SR + 0.002, SR + 0.002), (0, 0, -GE_BUTT + 0.085, SR + 0.0025, SR + 0.0025),
         (0, 0, -GE_BUTT + 0.09, SR + 0.0005, SR + 0.0005)], 'patina', seg=16, M=MG)                 # 鐏
loft(P, [(0, 0, TOP - 0.025, SR + 0.002, SR + 0.002), (0, 0, TOP + 0.06, 0.012, 0.012)], 'patina', seg=16, M=MG)   # 矛骹
loft(P, [(0, 0, TOP + 0.05, 0.006, 0.012), (0, 0, TOP + 0.10, 0.006, 0.030), (0, 0, TOP + 0.19, 0.0045, 0.023),
         (0, 0, TOP + 0.265, 0.0015, 0.003)], 'blade', seg=8, M=MG, n=1.0, smooth=False)             # 矛刺
GEZ = TOP - 0.075
MB = MG @ T(0, 0, GEZ) @ Rx(-97, 4)          # 援: 橫出, 略上翹
loft(P, [(0, 0, -0.085, 0.003, 0.016), (0, 0, -0.022, 0.004, 0.021), (0, 0, 0.022, 0.005, 0.030),
         (0, -0.004, 0.10, 0.005, 0.030), (0, -0.002, 0.19, 0.004, 0.022), (0, 0.004, 0.245, 0.0012, 0.003)],
     'blade', seg=8, M=MB, n=1.0, smooth=False)
loft(P, [(0, 0.021, GEZ - 0.150, 0.002, 0.004), (0, 0.021, GEZ - 0.12, 0.003, 0.008), (0, 0.021, GEZ - 0.02, 0.003, 0.008)],
     'blade', seg=8, M=MG, n=1.0, smooth=False)                                                      # 胡
for z in (GEZ - 0.13, GEZ - 0.095, GEZ - 0.055, GEZ + 0.045):                                        # 纏繩
    for k in range(4):
        zz = z - 0.008 + k * 0.0052
        tube(P, [MG @ Vector(((SR + 0.0018) * cos(a), (SR + 0.0018) * sin(a), zz + 0.0026 * a / pi)) for a in [2 * pi * q / 12 for q in range(13)]],
             0.0024, 'leather_dark', seg=5)
for k, (dx, dy) in enumerate(((0.019, 0.004), (-0.017, 0.008))):
    tube(P, [MG @ Vector((dx, dy, GEZ - 0.14)), MG @ Vector((dx * 1.5, dy * 2, GEZ - 0.22)),
             MG @ Vector((dx * 1.3, dy * 3, GEZ - 0.30 - 0.03 * k))], [(0.0015, 0.004), (0.0015, 0.004), (0.001, 0.002)], 'leather', seg=6)

# ----------------------------------------------------------------------------
# 十二石強弩 (prop.R 骨) —— local z = 前, local y = 弩臂上方, local x = 弓展方向
# ----------------------------------------------------------------------------
P = part('Crossbow', 'prop.R', 'Weapons')
MC = Matrix(((0, 1, 0), (0, 0, -1), (-1, 0, 0))).to_4x4()   # 欄: X=(0,0,-1) Y=(1,0,0) Z=(0,-1,0)
MC.translation = G_R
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
loft(P, [(0, 0.034, 0.13, 0.0038, 0.0038), (0, 0.034, 0.50, 0.0038, 0.0038)], 'wood', seg=6, M=MC)   # 弩矢
loft(P, [(0, 0.034, 0.50, 0.006, 0.006), (0, 0.034, 0.555, 0.001, 0.001)], 'bronze', seg=6, M=MC, n=1.0, smooth=False)


build_rig('WeiWuzu')
common_actions(READY, (4.0, 6.0), drop=(90, 90), ends=((GE_BUTT, 0.0), None))
make_action('Strike_Ge', [(1, READY), (10, pose_strike_windup()), (15, pose_strike_hit()), (20, pose_strike_hit()), (32, READY)])
core.arm.animation_data.action = bpy.data.actions['Stand_Ready']
set_atlas({
    'WeiBody': (2048, ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Thigh', 'Shin', 'Foot', 'Hips_Belt')),
    'WeiArmor': (4096, ('Torso', 'Pauldron', 'Tasset', 'Flap', 'Quiver_Strap')),
    'WeiGear': (2048, ('Helmet', 'Plume', 'Quiver', 'Scabbard', 'RationBag')),
    'WeiGe': (2048, ('Ge_Halberd',)),              # 武器各自一組貼圖, 可以單獨拿去用
    'WeiCrossbow': (2048, ('Crossbow',)),
    'Sword': (1024, ('Sword',)),
})

if __name__ == '__main__':
    finish('wei_wuzu', ('Ge_Halberd', 'Crossbow', 'Sword'),
           [('Ge_Halberd', 'ge_halberd', None), ('Crossbow', 'crossbow', None), ('Sword', 'sword_sheathed', None),
            ('Sword', 'sword', SWORD_HAND @ MS.inverted())])
