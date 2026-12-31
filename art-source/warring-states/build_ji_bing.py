"""
戰國 戟兵 (皮甲步卒) —— 和魏武卒同一副骨架, 臉 (heads/) 與動作通用
執行:  blender -b -P build_ji_bing.py      或      python build_ji_bing.py (pip 的 bpy)
需要同資料夾的 soldier_core.py、dims.py 與 organic/*.npz。
輸出: ji_bing.blend (含程序化材質) / ji_bing.gltf (烘好的貼圖, 不含武器) / weapons/ji_halberd.gltf
裝束: 皮胄 (髮髻由盔頂露出)、中衣交領、赭紅長袖袍、鉚釘皮甲與披膊、皮甲裙、寬皮帶、束腕、行縢 (綁腿)、布履; 右手持戟, 左腰佩劍。
"""
import soldier_core as core
from soldier_core import *
from soldier_core import _finish, _ac

# UNIT=che: 戰車乘員 (車兵) —— 同一套皮甲, 改穿米色袍; 另有可換的束髮髻 (不戴盔)、背上的箭箙、弓, 以及御車 / 持弓動作
CHE = os.environ.get('UNIT', 'ji') == 'che'
NAME, PREFIX, AT = ('che_bing', 'CheBing', 'Che') if CHE else ('ji_bing', 'JiBing', 'Ji')
core.PAULDRON_SPLAY = 0.32

mat('hide1', (0.150, 0.074, 0.041), 0.58)        # 皮甲片
mat('hide2', (0.125, 0.062, 0.035), 0.62)
mat('hide3', (0.175, 0.086, 0.046), 0.55)
mat('hide_rim', (0.095, 0.045, 0.025), 0.66)     # 甲片包邊、盔上的皮條
mat('cap', (0.150, 0.074, 0.042), 0.60)          # 皮胄
mat('robe', (0.560, 0.470, 0.310) if CHE else (0.420, 0.165, 0.135), 0.95)         # 麻袍: 戟兵赭紅, 車兵米色
mat('wrap', (0.560, 0.440, 0.270), 0.95)         # 束腕 / 行縢的布條
mat('khaki', (0.400, 0.320, 0.190), 0.94)        # 褲
mat('shoe', (0.150, 0.085, 0.045), 0.72)         # 布履
mat('belt', (0.240, 0.135, 0.062), 0.60)         # 寬皮帶
mat('iron', (0.230, 0.230, 0.240), 0.36, 1.0)    # 戟頭
mat('stud', (0.300, 0.200, 0.080), 0.42, 1.0)    # 鉚釘
HIDE = ['hide1', 'hide1', 'hide2', 'hide3']
PLATE = dict(cords=False, deco='rivets', mats=HIDE, th=0.0036, wf=0.555, hf=0.585, stud_mat='stud')      # 上身: 四角鉚釘
LACE = dict(cords=False, deco='lace', mats=HIDE, th=0.0036, wf=0.56, hf=0.60, lace_mat='string')                              # 甲裙: 橫向縫綴


def pose_ready():
    """三視圖的站姿: 右手持戟拄地, 左手自然下垂"""
    p = base_stance()
    arm_pose(p, -1, (-0.26, 0.12, -1.0), (-0.42, -0.85, 0.22), (0, 0, 1))
    b = fk(p)['prop.R'].to_3x3() @ Vector((0, 0, 1))
    p_world(p, 'prop.R', Rz(180 - math.degrees(math.atan2(b.y, b.x))))      # 戟枝朝角色右側
    arm_pose(p, 1, (0.17, 0.02, -1.0), (0.11, -0.12, -1.0), (0, -1, -0.12))
    return p


READY = pose_ready()
JI_BUTT = (fk(READY)['hand.R'] @ G_R).z          # 握點離地高度 -> 握點以下的柄長, 讓鐏剛好拄地

# ----------------------------------------------------------------------------
# 軀幹: 袍的肩 + 中衣交領 + 鉚釘皮甲
# ----------------------------------------------------------------------------
def back_lacing(P, zs):
    """後背中線的交叉繫繩"""
    for z in zs:
        for sg in (1, -1):
            pts = [strap_pt(sg * 0.026 * (2 * t - 1), z + 0.024 * (1 - 2 * t), False, 0.0165) for t in (0, 0.25, 0.5, 0.75, 1)]
            tube(P, pts, 0.0023, 'string', seg=5)
        sphere(P, strap_pt(0, z, False, 0.0185), 0.0042, 'string', seg=6, rings=4)


P = part('Torso_Chest', 'chest')
P.soft = torso_w                    # 身甲依高度在 hips / spine / chest 之間漸變, 彎腰扭腰時不會裂開
shoulder_cloth(P, 'robe')
loft(P, rings_of(TORSO, 4, 6, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 20, 4, 6, 2, axis_z, **PLATE)
loop = [torso_at(k / 72, 1.357, 0.0125) for k in range(72)]
bound_strap(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], 0.018, 0.007, 'hide_rim', closed=True)   # 甲上緣包邊
collar(P, 'linen', 'wrap', slim=0.62)                       # 中衣的交領
shoulder_straps(P, 'leather', studs=True)
back_lacing(P, (1.318, 1.258))

P = part('Torso_Abdomen', 'spine')
P.soft = torso_w
loft(P, [(0, -0.007, 1.250, 0.180, 0.134)] + rings_of(TORSO, 6, 10, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 20, 6, 9, 3, axis_z, **PLATE)
back_lacing(P, (1.188, 1.118))

build_heads()

# ----------------------------------------------------------------------------
# 皮胄: 貼頭的皮盔, 盔頂開孔露出髮髻, 兩側護耳以繫帶結在頷下
# ----------------------------------------------------------------------------
HM = helmet_frame()                                                                         # 盔的設計座標 -> 世界
HR = HM.to_3x3().normalized()
HY = 0.004
P = part('Helmet', 'head')
DOME = [(1.650, 0.1005, 0.1165), (1.676, 0.0985, 0.1140), (1.700, 0.0915, 0.1060), (1.720, 0.0790, 0.0915), (1.735, 0.0620, 0.0715),
        (1.745, 0.0440, 0.0500), (1.749, 0.0300, 0.0340)]
GUARD = [(1.652, 0.1015, 0.1175), (1.600, 0.1025, 0.1185), (1.560, 0.1000, 0.1150), (1.535, 0.0930, 0.1070)]
loft(P, [(0, HY, z, rx, ry) for z, rx, ry in DOME], 'cap', seg=40, caps=(False, False), M=HM)
loft(P, [(0, HY, 1.642, 0.1020, 0.1180), (0, HY, 1.645, 0.1040, 0.1200), (0, HY, 1.676, 0.1035, 0.1190), (0, HY, 1.679, 0.1005, 0.1160)],
     'hide_rim', seg=40, caps=(False, False), M=HM)                                                  # 額帶
loft(P, [(0, HY + 0.003 * k, z, rx, ry) for k, (z, rx, ry) in enumerate(GUARD)], 'cap', seg=32, a0=radians(-30), a1=radians(210), M=HM)   # 護頸
tube(P, [(GUARD[-1][1] * cos(a), HY + 0.009 + GUARD[-1][2] * sin(a), 1.535) for a in [radians(-30 + 240 * k / 32) for k in range(33)]],
     0.0034, 'hide_rim', seg=6, M=HM)
tube(P, [(0.031 * cos(a), HY + 0.035 * sin(a), 1.7495) for a in [2 * pi * k / 20 for k in range(20)]], 0.0042, 'hide_rim', seg=6, closed=True, M=HM)   # 盔頂孔緣


def cap_pt(a, z, off=0.0):
    rx, ry = lerp_tab(DOME, z) if z >= 1.650 else lerp_tab(GUARD, z)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a) + (0.003 * (1.652 - z) / 0.039 if z < 1.650 else 0), z))


def cap_nrm(q):
    return (q - HM @ Vector((0, HY, 1.615))).normalized()


for a_deg in (-90, 0, 90, 180):                                                                      # 四道皮條把盔分成四瓣
    zs = [1.7485, 1.745, 1.740, 1.730, 1.716, 1.698, 1.679]
    if a_deg == 90:
        zs += [1.640, 1.600, 1.560, 1.540]
    pts = [cap_pt(radians(a_deg), z, 0.0025) for z in zs]
    ribbon(P, pts, [cap_nrm(q) for q in pts], 0.019, 0.004, 'hide_rim')
    for j in ((2, 4, 5, 8, 10) if a_deg == 90 else (2, 4, 5)):
        stud(P, pts[j] + cap_nrm(pts[j]) * 0.0016, cap_nrm(pts[j]), Vector((0, 0, 1)), 0.0040, 'stud')
for k in range(14):                                                                                  # 額帶上的鉚釘
    a = radians(360 * (k + 0.5) / 14)
    q = HM @ Vector((0.1040 * cos(a), HY + 0.1198 * sin(a), 1.6605))
    stud(P, q, HR @ Vector((cos(a), sin(a), 0)), Vector((0, 0, 1)), 0.0040, 'stud')

FLAP = [(1.652, 0.1035, 0.1195), (1.600, 0.1040, 0.1200), (1.560, 0.1030, 0.1170), (1.520, 0.0975, 0.1100), (1.488, 0.0900, 0.1010)]


def S_earflap(s):
    def S(u, v):
        z = 1.652 - 0.164 * v
        half = radians(27) * (1 - 0.35 * v) * math.sqrt(max(0.02, 1 - max(0.0, (v - 0.5) / 0.5) ** 2.4))
        a = radians(-14 - 9 * v) + (2 * u - 1) * half
        rx, ry = lerp_tab(FLAP, z)
        return HM @ Vector((s * rx * cos(a), HY + ry * sin(a), z))
    return S


def HL(x, y, z):                       # 頭部區域座標 -> 世界
    return HC + Vector((x, y, z)) * HEAD_S


for s in (1, -1):                                                                                    # 護耳
    S = S_earflap(s)
    sheet(P, S, 10, 14, 'cap', thick=0.004 * s)
    rim = [S(0, k / 14) for k in range(15)] + [S(1, 1 - k / 14) for k in range(1, 15)]
    tube(P, rim, 0.0030, 'hide_rim', seg=6)
    q = S(0.5, 0.80)
    n = HR @ Vector((s * cos(radians(-21)), sin(radians(-21)), 0))
    stud(P, q + n * 0.001, n, Vector((0, 0, 1)), 0.0042, 'stud')
    tip = S(0.5, 0.97)
    cord = [tip, HL(s * 0.058, -0.045, -0.109), HL(s * 0.032, -0.059, -0.123), HL(s * 0.005, -0.066, -0.129)]   # 繫帶繞到頷下
    tube(P, cord, 0.0024, 'wrap', seg=6)
    tube(P, [HL(0, -0.068, -0.130), HL(s * 0.014, -0.074, -0.126), HL(s * 0.020, -0.073, -0.136), HL(s * 0.006, -0.069, -0.134)],
         0.0022, 'wrap', seg=5)                                                                      # 蝴蝶結的環
    tube(P, [HL(0, -0.068, -0.131), HL(s * 0.006, -0.070, -0.150), HL(s * 0.010, -0.068, -0.172 - 0.010 * s)], [0.0022, 0.0022, 0.0016], 'wrap', seg=5)
sphere(P, HL(0, -0.068, -0.131), 0.0046, 'wrap', seg=8, rings=5)

# 頭髮: 後頸露在盔下的髮根 + 盔頂的髮髻 (和盔做在一起, 臉部組件維持共用)
loft(P, [(0, HY, 1.610, 0.0975, 0.1135), (0, HY + 0.002, 1.560, 0.0950, 0.1100), (0, HY + 0.005, 1.535, 0.0880, 0.1010),
         (0, HY + 0.007, 1.518, 0.0760, 0.0880), (0, HY + 0.008, 1.508, 0.0660, 0.0770)], 'hair', seg=24, a0=radians(8), a1=radians(172), M=HM)
loft(P, [(0, HY, 1.730, 0.025, 0.027), (0, HY, 1.768, 0.022, 0.024)], 'hair', seg=14, M=HM)
band(P, (0, HY), 1.756, 1.766, 0.0245, 0.0265, 'wrap', M=HM, seg=14)                                 # 束髮的布條
BUN = Vector((0, HY + 0.004, 1.788))
sphere(P, BUN, 0.030, 'hair', seg=16, rings=9, scale=(1.0, 1.08, 0.80), M=HM)
for k, (ax, ay, rr) in enumerate(((0, 0, 0.026), (38, 0, 0.024), (-38, 0, 0.024), (0, 40, 0.023), (0, -40, 0.023))):   # 盤繞的髮束
    MBun = HM @ T(BUN + Vector((0, 0, 0.002))) @ Rx(ax, 4) @ Ry(ay, 4)
    tube(P, [(rr * cos(t), rr * 1.06 * sin(t), 0.004 * sin(3 * t + k)) for t in [2 * pi * j / 16 for j in range(16)]],
         [(0.0075, 0.0085)] * 16, 'hair', seg=6, closed=True, M=MBun)

# ----------------------------------------------------------------------------
# 腰: 寬皮帶與帶扣 / 前後甲裙片
# ----------------------------------------------------------------------------
P = part('Hips_Belt', 'hips')
loft(P, [(0, 0, 1.0, 0.165, 0.120), (0, 0, 0.87, 0.165, 0.118), (0, 0, 0.80, 0.10, 0.085), (0, 0, 0.78, 0.045, 0.045)],
     'khaki', seg=24, n=NT)
loft(P, [(0, 0, 1.052, 0.1815, 0.1395), (0, 0, 0.972, 0.1815, 0.1395)], 'lacing', seg=40, n=NT, caps=(False, False))
band(P, (0, 0), 0.985, 1.047, 0.190, 0.148, 'belt', seg=48, n=NT)
for z in (0.9915, 1.0405):
    loop = [Vector((*se_arc(k / 96, 0.1902, 0.1482, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
box(P, (0, -0.1525, 1.016), (0.058, 0.010, 0.054), 'bronze')                                         # 方形帶扣
box(P, (0, -0.1585, 1.016), (0.036, 0.006, 0.032), 'belt')
tube(P, [(-0.030, -0.1600, 1.016), (0.000, -0.1625, 1.016), (0.026, -0.1610, 1.016)], 0.0030, 'bronze', seg=6)
box(P, (0.060, -0.1500, 1.016), (0.014, 0.010, 0.066), 'belt', M=Rz(0, 4))                           # 帶環
box(P, (0, 0, 0), (0.070, 0.006, 0.036), 'belt', M=T(0.118, -0.1335, 1.006) @ Rz(22, 4) @ Ry(14, 4))   # 穿過帶扣垂下的帶尾

JSKIRT = [(0.995, 0.178, 0.136, 0.0), (0.850, 0.197, 0.157, -0.003), (0.700, 0.211, 0.172, -0.005)]

for nm, bn, uc, a_c in (('Flap_Front', 'flap_front', 0.75, -pi / 2), ('Flap_Back', 'flap_back', 0.25, pi / 2)):
    P = part(nm, bn)
    prof = [(0.992, 0.178, 0.136, 0.0), (0.820, 0.200, 0.160, -0.004), (0.650, 0.214, 0.176, -0.006)]
    loft(P, [(0, cy, z, rx + 0.011, ry + 0.011) for (z, rx, ry, cy) in prof], 'lacing', seg=10, n=NT, a0=a_c - 0.46, a1=a_c + 0.46)
    lamellar(P, prof_surface(prof, NT, 0.013), uc - 0.085, uc + 0.085, 4, 0, 2, 5, axis_z, **LACE)
    sheet(P, hem_surface(a_c - 0.55, a_c + 0.55, 0.97, 0.505, 3.0 + a_c, 0.022), 28, 22, 'robe', thick=-0.003)
    Sb = prof_surface(prof, NT, 0.0235)                                   # 甲片外緣的皮革包邊
    for path in ([(uc - 0.0895, 0.04 + 1.96 * k / 14) for k in range(15)], [(uc + 0.0895, 0.04 + 1.96 * k / 14) for k in range(15)],
                 [(uc - 0.0895 + 0.179 * k / 8, 2.0) for k in range(9)]):
        pts = [Sb(u, v) for u, v in path]
        bound_strap(P, pts, [(q - axis_z(q)).normalized() for q in pts], 0.015, 0.006, 'hide_rim')
    for du in (-0.0895, 0.0895):
        q = Sb(uc + du, 2.0)
        stud(P, q + (q - axis_z(q)).normalized() * 0.003, q - axis_z(q), Vector((0, 0, 1)), 0.0045, 'stud')

# ----------------------------------------------------------------------------
# 左右對稱部位
# ----------------------------------------------------------------------------
BOOT = load('boot')
_bc = BOOT['v'][BOOT['f']].mean(axis=1)
SLEEVE = [(SH - 0.065, 0.057, 0.035), (EL - 0.050, 0.061, 0.050), (EL, 0.059, 0.060), (0.540, 0.061, 0.070),
          (0.575, 0.057, 0.060), (0.598, 0.0485, 0.020), (0.612, 0.0440, 0.0)]                        # (x, 半徑, 皺褶量)
ARMWRAP = [(0.588, 0.0480), (0.620, 0.0455), (0.660, 0.0395), (0.700, 0.0330), (0.720, 0.0305)]
TROUSER_R = [(0.96, 0.086, 0.0, 0.03), (0.80, 0.090, 0.0, 0.05), (0.62, 0.082, -0.004, 0.06), (0.50, 0.074, -0.008, 0.07),
             (0.45, 0.078, -0.004, 0.11), (0.42, 0.075, 0.002, 0.10), (0.400, 0.061, 0.006, 0.05), (0.385, 0.056, 0.006, 0.0)]
CALF = [(0.435, 0.049, 0.004), (0.400, 0.051, 0.006), (0.340, 0.057, 0.012), (0.280, 0.052, 0.011), (0.200, 0.042, 0.007),
        (0.140, 0.037, 0.004), (0.118, 0.0375, 0.003)]                                                # (z, 半徑, 中心 y)


def build_side(s):
    sfx = '.L' if s > 0 else '.R'
    mir = s < 0
    mx = MX(s)
    A = mx @ T(0, 0, AZ) @ Ry(90, 4)       # 手臂座標: local z = 沿手臂向外, local x = 向下, local y = 世界 y
    aw, lw = arm_w(sfx), leg_w(sfx)

    # --- 長袖 (上臂 / 前臂兩個部件, 肘部同一圈頂點 -> 彎曲連續) ---
    def S_sleeve(xa, xb):
        def S(u, v):
            th = 2 * pi * u
            x = xa + (xb - xa) * v
            r, amp = lerp_tab(SLEEVE, x)
            k = 1 + amp * folds(th, x * 2, 4, 1.3 * s) + 0.018 * sin(x * 70 + 2 * sin(th * 2)) * sstep(0.612, 0.585, x)
            return mx @ Vector((x, r * k * sin(th) * 1.02, AZ - 0.004 - r * k * cos(th)))
        return S
    sheet(part('UpperArm' + sfx, wfn=aw), S_sleeve(SH - 0.065, EL), 40, 26, 'robe', closed_u=True)
    P = part('Forearm' + sfx, wfn=aw)
    sheet(P, S_sleeve(EL, 0.612), 40, 12, 'robe', closed_u=True)

    def S_awrap(u, v):                                                                           # 束腕: 布條螺旋纏繞
        th = 2 * pi * u
        x = 0.588 + (0.720 - 0.588) * v
        r = lerp_tab(ARMWRAP, x)[0]
        ph = (x / 0.024 + s * u) % 1.0
        k = 1 + 0.075 * (1 - ph) + 0.012 * sin(th * 5 + x * 60)
        return mx @ Vector((x, r * k * sin(th), AZ - r * k * cos(th)))
    sheet(P, S_awrap, 28, 44, 'wrap', closed_u=True)
    add_mesh(P, ARM, 'skin', fmask=_ac[:, 0] >= 0.655, mirror=mir)

    # --- 披膊: 三排鉚釘皮甲片 ---
    P = part('Pauldron' + sfx, 'pauldron' + sfx)
    z0, z1 = SH - 0.030, SH + 0.155

    def S_p(u, v, r0=0.0665):
        t = radians(94 + 172 * u)
        r = r0 + 0.006 * v
        return A @ Vector((r * cos(t), r * sin(t) * 1.04, z0 + (z1 - z0) * v))
    loft(P, [(0, 0, z0, 0.0645, 0.0675), (0, 0, z1, 0.0705, 0.0735)], 'lacing', seg=14, M=A, a0=radians(94), a1=radians(266))
    lamellar(P, S_p, 0, 1, 4, 0, 1, 3, lambda c: Vector((c.x, 0, AZ)), **PLATE)
    for path in ([(0.0, k / 10) for k in range(11)], [(1.0, k / 10) for k in range(11)], [(k / 14, 0.0) for k in range(15)],
                 [(k / 14, 1.0) for k in range(15)]):
        pts = [S_p(u, v, 0.0770) for u, v in path]
        bound_strap(P, pts, [(q - Vector((q.x, 0, AZ))).normalized() for q in pts], 0.014, 0.005, 'hide_rim')

    build_hands(s)

    # --- 褲 (大腿 / 小腿, 膝蓋處同一圈頂點 -> 彎曲連續), 褲腳收進行縢 ---
    def S_trouser(z_a, z_b):
        def S(u, v):
            th = 2 * pi * u
            z = z_a + (z_b - z_a) * v
            r, cy, amp = lerp_tab(TROUSER_R, z)
            k = 1 + amp * folds(th, z, 5, 2.0 * s) + 0.018 * sin(z * 85 + 3 * sin(th * 2 + s)) * sstep(0.60, 0.50, z)
            return mx @ Vector((HIPX + r * k * cos(th), cy + r * 1.05 * k * sin(th), z))
        return S
    sheet(part('Thigh' + sfx, wfn=lw), S_trouser(0.96, KNEEZ), 36, 40, 'khaki', closed_u=True)
    P = part('Shin' + sfx, wfn=lw)
    sheet(P, S_trouser(KNEEZ, 0.385), 36, 16, 'khaki', closed_u=True)

    def S_lwrap(u, v):                                                                           # 行縢: 布條由踝往上螺旋纏到膝下
        th = 2 * pi * u
        z = 0.435 + (0.118 - 0.435) * v
        r, cy = lerp_tab(CALF, z)
        ph = (z / 0.036 - s * u) % 1.0
        k = 1 + 0.075 * ph + 0.010 * sin(th * 4 + z * 40)
        return mx @ Vector((HIPX + r * k * cos(th), cy + r * 1.03 * k * sin(th), z))
    sheet(P, S_lwrap, 28, 80, 'wrap', closed_u=True)
    tube(P, [mx @ Vector((HIPX + 0.0535 * cos(a), 0.006 + 0.0545 * sin(a), 0.404 + 0.003 * sin(2 * a))) for a in [2 * pi * k / 18 for k in range(18)]],
         0.0026, 'wrap', seg=5, closed=True)                                                     # 膝下的繫繩
    tube(P, [mx @ Vector((HIPX + 0.050, 0.006, 0.404)), mx @ Vector((HIPX + 0.060, 0.000, 0.385)), mx @ Vector((HIPX + 0.058, -0.004, 0.360))],
         [0.0026, 0.0024, 0.0016], 'wrap', seg=5)

    # --- 布履: 鞋身沿用靴的腳掌, 鞋口收到踝部, 踝上繫帶 ---
    P = part('Foot' + sfx, wfn=lw)
    add_mesh(P, BOOT, 'shoe', mats=['shoe', 'leather_dark'], fmask=_bc[:, 2] < 0.115, mirror=mir)
    loft(P, [(HIPX - 0.0015, -0.0105, 0.106, 0.0520, 0.0680), (HIPX - 0.001, -0.0050, 0.124, 0.0465, 0.0540),
             (HIPX, 0.0020, 0.139, 0.0420, 0.0450), (HIPX, 0.0030, 0.146, 0.0400, 0.0425)], 'shoe', seg=24, M=mx, caps=(False, False))
    tube(P, [mx @ Vector((HIPX + 0.0432 * cos(a), 0.002 + 0.0462 * sin(a), 0.134)) for a in [2 * pi * k / 18 for k in range(18)]],
         0.0026, 'wrap', seg=5, closed=True)
    for d in (1, -1):
        tube(P, [mx @ Vector((HIPX, -0.0445, 0.134)), mx @ Vector((HIPX + d * 0.014, -0.056, 0.130)), mx @ Vector((HIPX + d * 0.020, -0.062, 0.116))],
             [0.0024, 0.0022, 0.0015], 'wrap', seg=5)

    # --- 皮甲裙 (跟著 thigh 動) + 袍的下襬 ---
    P = part('Tasset' + sfx, 'tasset' + sfx)
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    u0, u1 = (-0.25, 0.25) if s > 0 else (0.25, 0.75)
    loft(P, [(0, cy, z, rx, ry) for (z, rx, ry, cy) in JSKIRT], 'lacing', seg=22, n=NT, a0=a0, a1=a1)
    lamellar(P, prof_surface(JSKIRT, NT), u0, u1, 9, 0, 2, 4, axis_z, **LACE)
    loft(P, [(0, -0.005, 0.712, 0.2175, 0.1785), (0, -0.005, 0.692, 0.2185, 0.1795)], 'hide_rim', seg=22, n=NT, a0=a0, a1=a1, smooth=False)
    sheet(P, hem_surface(a0, a1, 0.76, 0.505, 1.7 * s), 56, 14, 'robe', thick=-0.003)
    loop = [Vector((*se(a0 + (a1 - a0) * k / 60, 0.2183, 0.1793, NT), 0.702)) + Vector((0, -0.005, 0)) for k in range(61)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)


build_side(1)
build_side(-1)

if CHE:                                                                                              # 車左 (射手) 不戴盔: 束髮髻; 背箭箙; 持弓
    P = part('Hair', 'head', 'Gear')
    hair_fitted(P)
    P = part('Quiver_Strap', 'chest', 'Gear')              # 車左的背帶是另外匯出的零件 (掛在 chest), 維持硬綁
    quiver_strap(P, 'leather', 0.0165)
    P = part('Quiver', 'quiver', 'Gear')
    back_quiver(P)
    P = part('Bow', 'prop.L', 'Weapons')
    bow(P, BOW_GRIP)

# ----------------------------------------------------------------------------
# 裝備: 劍 / 腰間布袋
# ----------------------------------------------------------------------------
MS = sword_and_scabbard('leather')
P = part('RationBag', 'bag', 'Gear')
ration_bag(P, Vector((-0.262, 0.040, 0.900)), 0.60, hang=((-0.222, 0.036, 0.985), (-0.194, 0.030, 1.012)))

# ----------------------------------------------------------------------------
# 戟 (prop.R 骨) —— local z = 柄的前端方向, local y = 戟枝 (橫刃) 方向
# ----------------------------------------------------------------------------
P = part('Ji_Halberd', 'prop.R', 'Weapons')
MJ = T(G_R) @ Rx(90, 4)
TOP = 0.62
SR = GRIP_R - 0.001
loft(P, [(0, 0, -JI_BUTT + 0.06, SR, SR), (0, 0, TOP, SR - 0.001, SR - 0.001)], 'wood', seg=16, M=MJ)
loft(P, [(0, 0, -JI_BUTT, 0.004, 0.004), (0, 0, -JI_BUTT + 0.05, SR + 0.002, SR + 0.002), (0, 0, -JI_BUTT + 0.085, SR + 0.0025, SR + 0.0025),
         (0, 0, -JI_BUTT + 0.09, SR + 0.0005, SR + 0.0005)], 'bronze', seg=16, M=MJ)                 # 鐏
loft(P, [(0, 0, TOP - 0.115, SR + 0.0005, SR + 0.0005), (0, 0, TOP - 0.110, SR + 0.0030, SR + 0.0030), (0, 0, TOP - 0.010, SR + 0.0025, SR + 0.0025),
         (0, 0, TOP + 0.045, 0.0105, 0.0105)], 'iron', seg=16, M=MJ)                                 # 骹 (套在柄端的鐵筒)
loft(P, [(0, 0, TOP + 0.035, 0.0055, 0.0105), (0, 0, TOP + 0.085, 0.0055, 0.0235), (0, 0, TOP + 0.170, 0.0042, 0.0170),
         (0, 0, TOP + 0.290, 0.0012, 0.0025)], 'iron', seg=8, M=MJ, n=1.0, smooth=False)             # 刺 (矛尖)
JZ = TOP - 0.055
MB = MJ @ T(0, 0, JZ) @ Rx(-93, 4)           # 戟枝: 橫出, 略上翹
loft(P, [(0, 0, -0.060, 0.0030, 0.0120), (0, 0, -0.020, 0.0040, 0.0190), (0, 0, 0.022, 0.0050, 0.0270),
         (0, -0.004, 0.100, 0.0048, 0.0250), (0, -0.002, 0.185, 0.0036, 0.0180), (0, 0.004, 0.245, 0.0012, 0.0028)],
     'iron', seg=8, M=MB, n=1.0, smooth=False)
loft(P, [(0, 0.020, JZ - 0.115, 0.002, 0.004), (0, 0.020, JZ - 0.090, 0.003, 0.008), (0, 0.020, JZ - 0.018, 0.003, 0.008)],
     'iron', seg=8, M=MJ, n=1.0, smooth=False)                                                       # 胡 (貼著柄往下的一段刃)
for z in (TOP - 0.135, TOP - 0.180):                                                                 # 柄上的纏繩
    for k in range(4):
        zz = z - 0.008 + k * 0.0052
        tube(P, [MJ @ Vector(((SR + 0.0018) * cos(a), (SR + 0.0018) * sin(a), zz + 0.0026 * a / pi)) for a in [2 * pi * q / 12 for q in range(13)]],
             0.0024, 'leather_dark', seg=5)

# ----------------------------------------------------------------------------
# 骨架 / 動作 / 材質 / 匯出
# ----------------------------------------------------------------------------
build_rig(PREFIX)
common_actions(READY, (20.0, 4.0), drop=(0, 90), ends=(None, (JI_BUTT, 0.0)))
HIT = mirror_pose(pose_strike_hit())
make_action('Strike_Ji', [(1, READY), (10, mirror_pose(pose_strike_windup())), (15, HIT), (20, HIT), (32, READY)])
if CHE:
    make_action('Drive', [(1, pose_drive())])                                # 御者: 雙手握轡
    make_action('Hold_Bow', [(1, pose_bow())])                               # 車左: 提弓
    make_action('Aim_Bow', [(1, pose_bow()), (14, pose_bow(True)), (30, pose_bow(True))])
core.arm.animation_data.action = bpy.data.actions['Stand_Ready']


def shade_ji():
    for n in ('hide1', 'hide2', 'hide3'):
        shade(n, var=0.30, nscale=70, bump=0.40, bscale=380, rvar=0.18, bevel=0.0012, island=0.14, dirt=0.40, ao=0.80,
              edge=((0.34, 0.20, 0.11), 0.5))
    shade('cap', var=0.32, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.32, ao=0.7, edge=((0.32, 0.19, 0.10), 0.5))
    shade('hide_rim', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.7, edge=((0.24, 0.14, 0.08), 0.5))
    shade('belt', var=0.30, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.30, ao=0.7, edge=((0.40, 0.25, 0.13), 0.5))
    shade('shoe', var=0.30, nscale=30, bump=0.50, bscale=420, rvar=0.16, dirt=0.35, mud=0.55, ao=0.7)
    shade('robe', var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80, ao=0.65, weave=260)
    shade('wrap', var=0.16, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.25, mud=0.50, ao=0.70, weave=300)
    shade('khaki', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('iron', var=0.25, nscale=70, bump=0.10, bscale=700, rvar=0.14, bevel=0.0008, ao=0.4,
          second=((0.10, 0.06, 0.04), 0.70, 0.3, 0.70), edge=((0.55, 0.55, 0.57), 0.7))
    shade('stud', var=0.28, nscale=45, bump=0.25, bscale=300, rvar=0.16, ao=0.6, edge=((0.62, 0.44, 0.17), 0.7))


ATL = {
    AT + 'Body': (2048, ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Thigh', 'Shin', 'Foot', 'Hips_Belt')),
    AT + 'Armor': (4096, ('Torso', 'Pauldron', 'Tasset', 'Flap')),
    AT + 'Gear': (2048, ('Helmet', 'Scabbard', 'RationBag') + (('Hair', 'Quiver', 'Quiver_Strap') if CHE else ())),
    'Ji': (2048, ('Ji_Halberd',)),
    'Sword': (1024, ('Sword',)),                 # 劍和魏武卒共用
}
if CHE:
    ATL['Bow'] = (1024, ('Bow',))
set_atlas(ATL)

if __name__ == '__main__':
    if CHE:          # 戟的貼圖沿用戟兵烘好的; 髮髻、箭箙、弓各自單獨匯出 (座標 = 所掛骨頭的區域座標)
        finish(NAME, ('Ji_Halberd', 'Sword', 'Bow', 'Hair', 'Quiver', 'Quiver_Strap'),
               [('Bow', 'bow', None), ('Hair', 'parts/hair_topknot', None), ('Quiver', 'parts/quiver', None),
                ('Quiver_Strap', 'parts/quiver_strap', None)],
               export_heads=False, shade_extra=shade_ji, cached=(*('Head_' + t for t in FACE_TAGS), 'Sword', 'Ji'))
    else:
        finish(NAME, ('Ji_Halberd', 'Sword'), [('Ji_Halberd', 'ji_halberd', None)], export_heads=False, shade_extra=shade_ji,
               cached=(*('Head_' + t for t in FACE_TAGS), 'Sword'))
