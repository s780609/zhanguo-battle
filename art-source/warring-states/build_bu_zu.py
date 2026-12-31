"""
戰國 灰綠袍步卒系列 —— 弩兵 / 弓兵 / 長戟步兵 / 盾兵 / 秦國銳士 / 重騎兵 / 趙國胡服騎射 / 齊國技擊
同一副骨架 (和魏武卒、戟兵相同), 同一套身體與貼圖, 靠換零件組成八個兵種:
    頭上: Hair (頭巾 + 髮髻)  或  Helmet (冑 + 護頸甲片)
    肩上: Pauldron.L/R (披膊)            背後: Quiver + Quiver_Strap (箭箙)
    秦銳士: QinCollar (盆領) / QinTasset + QinFlap (長甲裙, 取代 Tasset + Flap) / QinBracer / QinGreave / QinBrow (冑額飾)
    重騎兵: CavBoot.L/R (長靴, 取代 Wrap + Foot) / CavBowcase (左腰的弓囊) / Quiver (不用背帶, 掛在腰帶上) / QinBracer
    趙國胡服騎射 (零件寫在 zhao_parts.py): ZhaoCap (毛邊皮帽) / ZhaoTorso (整片皮甲, 取代 Torso_*) / ZhaoSkirt + ZhaoFlap (袍襬, 取代甲裙)
                  / CavBoot / QinBracer / Quiver
    齊國技擊 (零件寫在 qi_parts.py): JijiPlume (盔頂的羽) / JijiPouch (腰囊) / JijiBow (背後的弓) / Helmet / Pauldron / Quiver;
                  袍褲是換色版 (core.PALETTES['qi']): 網格和 UV 不變, 只多兩張底色貼圖 QiBody / QiArmor
    另有獨立的箭與弩矢 (projectiles.py)
執行:  python build_bu_zu.py        (NOBAKE=1 只存 bu_zu.blend)
輸出:  bu_zu.blend (全部零件都在, 預設顯示長戟步兵) / nu_bing.gltf gong_bing.gltf chang_ji.gltf dun_bing.gltf qin_ruishi.gltf zhong_qibing.gltf
       zhao_qishe.gltf qi_jiji.gltf
       weapons/crossbow_light.gltf bow.gltf long_ji.gltf ge_long.gltf shield.gltf long_sword.gltf spear.gltf ji_cross.gltf arrow.gltf bolt.gltf
"""
import soldier_core as core
from soldier_core import *
from soldier_core import _finish, _ac

core.PAULDRON_SPLAY = 0.14

mat('bz1', (0.040, 0.017, 0.014), 0.46)          # 甲片: 暗紅褐色髹漆皮
mat('bz2', (0.031, 0.014, 0.012), 0.50)
mat('bz3', (0.052, 0.021, 0.016), 0.44)
mat('bz_rim', (0.090, 0.042, 0.024), 0.62)       # 甲緣包邊的皮
mat('bz_lace', (0.260, 0.028, 0.022), 0.80)      # 編甲的紅繩
mat('robe', (0.165, 0.180, 0.118), 0.95)         # 灰綠麻袍
mat('robe_col', (0.165, 0.180, 0.118), 0.95)     # 袍的領 / 下襬的緣: 和袍同色, 分成獨立材質是為了換色版 (齊) 能另外上色
mat('robe_hem', (0.165, 0.180, 0.118), 0.95)
mat('robe_alt', (0.165, 0.180, 0.118), 0.95)
mat('robe_sk', (0.165, 0.180, 0.118), 0.95)       # 袍襬 (甲裙下露出的那一截): 和袍同色, 另立一個材質讓換色版能把襬和袖分開     # 右袖和右肩: 同色, 獨立材質是為了能做左右異色的袍 (齊國藍袍版)
mat('trous', (0.078, 0.090, 0.062), 0.94)        # 深灰綠的褲
mat('wrap', (0.380, 0.325, 0.220), 0.95)         # 行縢 (米色綁腿)
mat('wcord', (0.250, 0.190, 0.105), 0.90)        # 綁腿上交叉的細繩
mat('awrap', (0.090, 0.047, 0.027), 0.78)        # 束腕的皮條
mat('belt', (0.200, 0.105, 0.050), 0.60)
mat('headband', (0.120, 0.122, 0.108), 0.92)     # 頭巾
mat('helm_d', (0.082, 0.044, 0.030), 0.46)       # 冑
mat('straw', (0.420, 0.310, 0.150), 0.92)        # 草鞋
mat('stud', (0.300, 0.200, 0.080), 0.42, 1.0)
mat('scab_dark', (0.040, 0.026, 0.020), 0.42)    # 劍鞘
mat('bronze_g', (0.150, 0.205, 0.140), 0.46, 0.85)   # 戟 / 戈頭: 泛綠的青銅
mat('gold_b', (0.420, 0.300, 0.110), 0.30, 1.0)  # 銳士長劍: 磨亮的青銅
mat('lacq_red', (0.300, 0.030, 0.024), 0.30)     # 盾面: 紅漆
mat('lacq_blk', (0.030, 0.020, 0.018), 0.32)     # 盾面: 黑漆紋
mat('plank', (0.130, 0.075, 0.040), 0.70)        # 盾背木板
mat('boot_l', (0.105, 0.058, 0.032), 0.66)       # 騎兵長靴
mat('case_l', (0.150, 0.080, 0.042), 0.62)       # 弓囊
LAMS = ['bz1', 'bz1', 'bz2', 'bz3']
LAM = dict(cords=True, mats=LAMS, th=0.0030, wf=0.585, hf=0.62, cord_mat='bz_lace', cord_w=0.0017)
HM = helmet_frame()
HR = HM.to_3x3().normalized()
HY = 0.004


# ----------------------------------------------------------------------------
# 各兵種的持械站姿
# ----------------------------------------------------------------------------
def pose_pole():
    """長柄: 右手持柄拄地, 左手自然下垂"""
    p = base_stance()
    arm_pose(p, -1, (-0.26, 0.12, -1.0), (-0.42, -0.85, 0.22), (0, 0, 1))
    roll_prop(p, 'prop.R', (0, 0, 1), (-1, 0, 0))                           # 橫刃朝角色右側
    arm_pose(p, 1, (0.17, 0.02, -1.0), (0.11, -0.12, -1.0), (0, -1, -0.12))
    return p


def pose_shield(p):
    """左手提盾護在身體左前方"""
    arm_pose(p, 1, (0.26, -0.10, -1.0), (0.16, -0.50, -0.86), (-1, 0.04, 0.10))
    roll_prop(p, 'prop.L', (1, 0, 0), (0.10, -1, 0))
    return p


def pose_nu():
    """弩兵: 右手提弩垂在身前"""
    p = base_stance()
    arm_pose(p, -1, (-0.20, 0.02, -1.0), (-0.10, -0.38, -1.0), (0.42, -0.62, -0.66))
    roll_prop(p, 'prop.R', (1, 0, 0), (0.3, -0.3, 1))
    arm_pose(p, 1, (0.17, 0.02, -1.0), (0.11, -0.12, -1.0), (0, -1, -0.12))
    return p


def pose_nu_aim():
    """舉弩瞄準: 右手握弩臂, 左手托前段"""
    p = base_stance(7, 10)
    arm_pose(p, -1, (-0.38, -0.42, -0.82), (0.30, -0.88, 0.36), (0.02, -1, 0.03))
    roll_prop(p, 'prop.R', (1, 0, 0), (0, 0, 1))
    arm_pose(p, 1, (0.02, -0.80, -0.60), (-0.40, -0.80, 0.42), (-1, 0, 0.1))
    p['chest'] = Rz(8)
    return p


def pose_sword():
    """秦銳士: 右手按劍, 劍尖拄地"""
    p = base_stance()
    arm_pose(p, -1, (-0.24, 0.02, -1.0), (-0.30, -0.62, -0.72), (0.0, 0.0, -1.0))
    roll_prop(p, 'prop.R', (1, 0, 0), (0, -1, 0))
    arm_pose(p, 1, (0.17, 0.02, -1.0), (0.11, -0.12, -1.0), (0, -1, -0.12))
    return p


def pose_ride():
    """騎姿: 跨坐, 骨架原點 = 鞍面上的坐點; 右手持矛直立, 左手在身前執韁"""
    p = {'hips_loc': Vector((0, 0.02, -(HIPZ - 0.115)))}
    for s, sfx in ((1, '.L'), (-1, '.R')):
        p['thigh' + sfx] = Ry(-s * 40) @ Rx(-50) @ Rz(s * 30)      # 大腿外張並外旋, 小腿才會貼著馬腹垂下
        p['shin' + sfx] = Rx(64)
        p['foot' + sfx] = Rx(-14) @ Rz(s * 8)
        p['tasset' + sfx] = Ry(-s * 6) @ Rx(24)
    p['flap_front'] = Rx(-58)
    p['flap_back'] = Rx(50)
    p['spine'] = Rx(3)
    arm_pose(p, -1, (-0.30, -0.05, -1.0), (-0.30, -0.90, 0.05), (0, 0.10, 1))
    roll_prop(p, 'prop.R', (0, 0, 1), (-1, 0, 0))
    arm_pose(p, 1, (0.16, -0.12, -1.0), (-0.22, -0.90, -0.05), (-0.3, -0.25, 1.0))
    return p


POLE = pose_pole()
POLE_BUTT = (fk(POLE)['hand.R'] @ G_R).z         # 握點離地高度 -> 握點以下的柄長, 讓鐏剛好拄地
SWORD_LEN = (fk(pose_sword())['hand.R'] @ G_R).z  # 長劍握點到劍尖

# ----------------------------------------------------------------------------
# 軀幹: 袍的肩 + 交領 + 紅繩編綴的甲
# ----------------------------------------------------------------------------
P = part('Torso_Chest', 'chest')
P.soft = torso_w                    # 身甲依高度在 hips / spine / chest 之間漸變, 彎腰扭腰時不會裂開
shoulder_cloth(P, 'robe')
_mi, _ma = P.mi('robe'), P.mi('robe_alt')
for _f in P.bm.faces:                # 右肩那一塊歸到 robe_alt, 和右袖連成一片
    if _f.material_index == _mi and _f.calc_center_median().x < -0.095:
        _f.material_index = _ma
loft(P, rings_of(TORSO, 4, 6, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 24, 4, 6, 3, axis_z, **LAM)
loop = [torso_at(k / 72, 1.357, 0.0125) for k in range(72)]
bound_strap(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], 0.018, 0.007, 'bz_rim', closed=True)   # 甲上緣包邊
collar(P, 'linen', 'robe_col', slim=0.80)
shoulder_straps(P, 'leather', studs=True)

P = part('Torso_Abdomen', 'spine')
P.soft = torso_w
loft(P, [(0, -0.007, 1.250, 0.180, 0.134)] + rings_of(TORSO, 6, 10, 0.003), 'lacing', seg=40, n=NT)
lamellar(P, S_TORSO, 0, 1, 24, 6, 9, 4, axis_z, **LAM)

build_heads()

# ----------------------------------------------------------------------------
# 頭上: 頭巾髮髻 (弩兵 / 弓兵)  或  冑 (長戟 / 盾 / 銳士)
# ----------------------------------------------------------------------------
P = part('Hair', 'head', 'Gear')
hair_fitted(P, band='headband', tails=True, pin=True)

P = part('Helmet', 'head', 'Gear')
DOME = [(1.650, 0.1005, 0.1165), (1.676, 0.0985, 0.1140), (1.700, 0.0915, 0.1060), (1.720, 0.0790, 0.0915), (1.735, 0.0620, 0.0715),
        (1.745, 0.0440, 0.0500), (1.751, 0.0240, 0.0270), (1.753, 0.0100, 0.0110)]
loft(P, [(0, HY, z, rx, ry) for z, rx, ry in DOME], 'helm_d', seg=40, caps=(False, True), M=HM)
loft(P, [(0, HY, 1.642, 0.1020, 0.1180), (0, HY, 1.645, 0.1040, 0.1200), (0, HY, 1.676, 0.1035, 0.1190), (0, HY, 1.679, 0.1005, 0.1160)],
     'bz_rim', seg=40, caps=(False, False), M=HM)                                                    # 額帶
loft(P, [(0, HY, 1.750, 0.0200, 0.0220), (0, HY, 1.756, 0.0185, 0.0200), (0, HY, 1.758, 0.0090, 0.0100), (0, HY, 1.768, 0.0070, 0.0075),
         (0, HY, 1.772, 0.0105, 0.0110), (0, HY, 1.779, 0.0120, 0.0125), (0, HY, 1.786, 0.0085, 0.0090), (0, HY, 1.789, 0.0020, 0.0020)],
     'bz_rim', seg=16, M=HM)                                                                         # 盔頂的鈕


def cap_pt(a, z, off=0.0):
    rx, ry = lerp_tab(DOME, z)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a), z))


def cap_nrm(q):
    return (q - HM @ Vector((0, HY, 1.615))).normalized()


for a_deg in (-90, -45, 0, 45, 90, 135, 180, 225):                                                   # 八道皮條, 條上釘鉚釘
    pts = [cap_pt(radians(a_deg), z, 0.0022) for z in (1.7495, 1.745, 1.740, 1.730, 1.716, 1.698, 1.679)]
    ribbon(P, pts, [cap_nrm(q) for q in pts], 0.015 if a_deg % 90 == 0 else 0.011, 0.0035, 'bz_rim')
    for j in ((2, 4, 5) if a_deg % 90 == 0 else (4,)):
        stud(P, pts[j] + cap_nrm(pts[j]) * 0.0014, cap_nrm(pts[j]), Vector((0, 0, 1)), 0.0036, 'stud')
for k in range(16):                                                                                  # 額帶上的鉚釘
    a = radians(360 * (k + 0.5) / 16)
    q = HM @ Vector((0.1040 * cos(a), HY + 0.1198 * sin(a), 1.6605))
    stud(P, q, HR @ Vector((cos(a), sin(a), 0)), Vector((0, 0, 1)), 0.0036, 'stud')
AV0, AV1 = radians(-8), radians(188)                                                                 # 護頸: 三排甲片由兩鬢繞到腦後, 往下略張


def S_av(u, v, off=0.0):
    a = AV0 + (AV1 - AV0) * u
    z = 1.648 - 0.142 * v
    k = 0.004 + 0.024 * max(v, 0.0) ** 1.2 + off
    return HM @ Vector(((0.1015 + k) * cos(a), HY + 0.004 * v + (0.1175 + k) * sin(a), z))


sheet(P, lambda u, v: S_av(u, v, -0.0025), 30, 6, 'lacing', thick=0.002)
lamellar(P, S_av, 0, 1, 13, 0, 1, 3, lambda c: HM @ Vector((0, HY, (HM.inverted() @ c).z)), **LAM)
pts = [S_av(k / 30, 1.0, 0.006) for k in range(31)]
tube(P, pts, 0.0032, 'bz_rim', seg=6)
FLAP = [(1.652, 0.1035, 0.1195), (1.600, 0.1050, 0.1210), (1.560, 0.1045, 0.1190), (1.520, 0.0990, 0.1120), (1.488, 0.0915, 0.1030)]


def S_earflap(s):
    def S(u, v):
        z = 1.652 - 0.150 * v
        half = radians(25) * (1 - 0.30 * v) * math.sqrt(max(0.02, 1 - max(0.0, (v - 0.5) / 0.5) ** 2.4))
        a = radians(-22 - 6 * v) + (2 * u - 1) * half
        rx, ry = lerp_tab(FLAP, z)
        return HM @ Vector((s * rx * cos(a), HY + ry * sin(a), z))
    return S


for s in (1, -1):                                                                                    # 護耳 (皮) 與頷下繫帶
    S = S_earflap(s)
    sheet(P, S, 10, 14, 'helm_d', thick=0.004 * s)
    rim = [S(0, k / 14) for k in range(15)] + [S(1, 1 - k / 14) for k in range(1, 15)]
    tube(P, rim, 0.0030, 'bz_rim', seg=6)
    for vv in (0.30, 0.72):
        q = S(0.5, vv)
        n = HR @ Vector((s * cos(radians(-24)), sin(radians(-24)), 0))
        stud(P, q + n * 0.001, n, Vector((0, 0, 1)), 0.0038, 'stud')
    tip = S(0.5, 0.97)
    tube(P, [tip, HL(s * 0.058, -0.045, -0.109), HL(s * 0.032, -0.059, -0.123), HL(s * 0.005, -0.066, -0.129)], 0.0024, 'wcord', seg=6)
    tube(P, [HL(0, -0.068, -0.131), HL(s * 0.006, -0.070, -0.150), HL(s * 0.010, -0.068, -0.170 - 0.008 * s)], [0.0022, 0.0022, 0.0016], 'wcord', seg=5)
sphere(P, HL(0, -0.068, -0.131), 0.0046, 'wcord', seg=8, rings=5)

P = part('QinBrow', 'head', 'Gear')                                                                  # 銳士冑的額飾: 尖拱形銅片
BROW = [(-34, 1.650, 1.668), (-22, 1.650, 1.684), (-10, 1.650, 1.700), (0, 1.650, 1.712), (10, 1.650, 1.700), (22, 1.650, 1.684), (34, 1.650, 1.668)]


def S_brow(u, v):
    d = -34 + 68 * u
    lo, hi = lerp_tab(BROW, d)
    z = lo + (hi - lo) * v
    rx, ry = lerp_tab(DOME, max(z, 1.650))
    a = radians(-90 + d)
    return HM @ Vector(((rx + 0.0065) * cos(a), HY + (ry + 0.0065) * sin(a), z))


sheet(P, S_brow, 20, 5, 'stud', thick=0.0035)
tube(P, [S_brow(k / 20, 1.0) + cap_nrm(S_brow(k / 20, 1.0)) * 0.003 for k in range(21)], 0.0030, 'bronze', seg=6)
tube(P, [S_brow(k / 20, 0.0) + cap_nrm(S_brow(k / 20, 0.0)) * 0.003 for k in range(21)], 0.0026, 'bronze', seg=6)
q = S_brow(0.5, 0.42)
sphere(P, q + cap_nrm(q) * 0.004, 0.0095, 'bronze', seg=10, rings=6, scale=(1, 1, 1))
for uu in (0.22, 0.78):
    q = S_brow(uu, 0.45)
    stud(P, q + cap_nrm(q) * 0.004, cap_nrm(q), Vector((0, 0, 1)), 0.0042, 'bronze')

P = part('QinCollar', 'chest')                                                                       # 盆領: 立在甲上緣的一圈甲片, 喉前開口
CA0, CA1 = radians(-62), radians(242)


def S_qc(u, v, off=0.0):
    a = CA0 + (CA1 - CA0) * u
    z = 1.515 - 0.085 * v
    r = 0.074 + 0.022 * max(v, 0.0) ** 1.3 + off
    return Vector((r * cos(a), 0.016 + (r + 0.006) * sin(a), z - 0.014 * max(0.0, -sin(a))))


sheet(P, lambda u, v: S_qc(u, v, -0.0025), 30, 5, 'lacing', thick=0.002)
lamellar(P, S_qc, 0, 1, 13, 0, 1, 2, lambda c: Vector((0, 0.016, c.z)), **LAM)
for vv in (0.0, 1.0):
    tube(P, [S_qc(k / 30, vv, 0.0055) for k in range(31)], 0.0032, 'bz_rim', seg=6)
for uu in (0.0, 1.0):
    tube(P, [S_qc(uu, k / 6, 0.0055) for k in range(7)], 0.0030, 'bz_rim', seg=6)

# ----------------------------------------------------------------------------
# 腰: 皮帶與帶扣 / 甲裙
# ----------------------------------------------------------------------------
P = part('Hips_Belt', 'hips')
loft(P, [(0, 0, 1.0, 0.165, 0.120), (0, 0, 0.87, 0.165, 0.118), (0, 0, 0.80, 0.10, 0.085), (0, 0, 0.78, 0.045, 0.045)],
     'trous', seg=24, n=NT)
loft(P, [(0, 0, 1.052, 0.1815, 0.1395), (0, 0, 0.972, 0.1815, 0.1395)], 'lacing', seg=40, n=NT, caps=(False, False))
band(P, (0, 0), 0.990, 1.044, 0.190, 0.148, 'belt', seg=48, n=NT)
for z in (0.996, 1.038):
    loop = [Vector((*se_arc(k / 96, 0.1902, 0.1482, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
box(P, (0, -0.1525, 1.017), (0.050, 0.010, 0.046), 'bronze')                                         # 帶扣
box(P, (0, -0.1585, 1.017), (0.030, 0.006, 0.026), 'belt')
tube(P, [(-0.026, -0.1600, 1.017), (0.000, -0.1625, 1.017), (0.022, -0.1610, 1.017)], 0.0028, 'bronze', seg=6)
box(P, (0.052, -0.1500, 1.017), (0.012, 0.010, 0.058), 'belt')                                       # 帶環
tail = [Vector((-0.060, -0.158, 1.010)), Vector((-0.082, -0.166, 0.985)), Vector((-0.090, -0.176, 0.930)), Vector((-0.093, -0.184, 0.860)),
        Vector((-0.094, -0.190, 0.800))]                                                             # 垂在右前的帶尾
ribbon(P, tail, [Vector((-0.25, -1, 0.1)).normalized()] * 5, 0.030, 0.004, 'belt')
box(P, (0, 0, 0), (0.032, 0.007, 0.030), 'bronze', M=T(-0.094, -0.191, 0.788))

SK_S = [(0.995, 0.178, 0.136, 0.0), (0.900, 0.193, 0.152, -0.002), (0.800, 0.204, 0.164, -0.004)]     # 短甲裙 (一般步卒)
SK_Q = [(0.995, 0.178, 0.136, 0.0), (0.830, 0.199, 0.159, -0.003), (0.670, 0.213, 0.175, -0.006)]     # 長甲裙 (銳士)
AP_S = [(0.992, 0.178, 0.136, 0.0), (0.845, 0.198, 0.158, -0.004), (0.700, 0.211, 0.172, -0.006)]     # 前後的舌形甲片
AP_Q = [(0.992, 0.178, 0.136, 0.0), (0.800, 0.203, 0.164, -0.004), (0.610, 0.217, 0.180, -0.007)]


def build_apron(nm, bn, uc, a_c, prof, rows, hw, cols, hem):
    """前 / 後的舌形甲片: 下緣兩角內收, 外圈皮革包邊"""
    P = part(nm, bn)
    loft(P, [(0, cy, z, rx + 0.011, ry + 0.011) for (z, rx, ry, cy) in prof], 'lacing', seg=10, n=NT,
         a0=a_c - hw * 2 * pi * 0.92, a1=a_c + hw * 2 * pi * 0.92)
    S = prof_surface(prof, NT, 0.013)
    vb = 2.0 * (rows - 1) / rows
    lamellar(P, S, uc - hw, uc + hw, cols, 0, vb, rows - 1, axis_z, **LAM)
    lamellar(P, S, uc - hw * 0.74, uc + hw * 0.74, cols - 1, vb, 2.0, 1, axis_z, **LAM)                # 最下一排少一片
    if hem:
        sheet(P, hem_surface(a_c - 0.55, a_c + 0.55, 0.97, 0.545, 3.0 + a_c, 0.022), 28, 22, 'robe_sk', thick=-0.003, band=(0.90, 1.0, 'robe_hem'))
    Sb = prof_surface(prof, NT, 0.0235)
    e = hw + 0.0045
    path = [(uc - e, 0.04 + (vb - 0.04) * k / 10) for k in range(11)] + [(uc - e * 0.80, 2.0 - (2.0 - vb) * 0.45), (uc - e * 0.70, 2.0)] \
        + [(uc - e * 0.70 + e * 1.40 * k / 8, 2.0) for k in range(1, 9)] + [(uc + e * 0.80, 2.0 - (2.0 - vb) * 0.45)] \
        + [(uc + e, vb - (vb - 0.04) * k / 10) for k in range(11)]
    pts = [Sb(u, v) for u, v in path]
    bound_strap(P, pts, [(q - axis_z(q)).normalized() for q in pts], 0.015, 0.006, 'bz_rim')


def build_tasset(nm, s, prof, rows, cols, hem):
    """左 / 右半圈的甲裙 (跟著大腿動) + 袍的下襬"""
    P = part(nm, 'tasset' + ('.L' if s > 0 else '.R'))
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    u0, u1 = (-0.25, 0.25) if s > 0 else (0.25, 0.75)
    loft(P, [(0, cy, z, rx, ry) for (z, rx, ry, cy) in prof], 'lacing', seg=22, n=NT, a0=a0, a1=a1)
    lamellar(P, prof_surface(prof, NT), u0, u1, cols, 0, 2, rows, axis_z, **LAM)
    zb, rxb, ryb, cyb = prof[-1]
    loft(P, [(0, cyb, zb + 0.012, rxb + 0.0065, ryb + 0.0065), (0, cyb, zb - 0.008, rxb + 0.0075, ryb + 0.0075)], 'bz_rim', seg=22, n=NT,
         a0=a0, a1=a1, smooth=False)
    if hem:
        sheet(P, hem_surface(a0, a1, 0.76, 0.545, 1.7 * s), 56, 14, 'robe_sk', thick=-0.003, band=(0.78, 1.0, 'robe_hem'))
    loop = [Vector((*se(a0 + (a1 - a0) * k / 60, rxb + 0.0073, ryb + 0.0073, NT), zb + 0.002)) + Vector((0, cyb, 0)) for k in range(61)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)


for nm, bn, uc, a_c in (('Flap_Front', 'flap_front', 0.75, -pi / 2), ('Flap_Back', 'flap_back', 0.25, pi / 2)):
    build_apron(nm, bn, uc, a_c, AP_S, 5, 0.082, 4, True)
    build_apron('Qin' + nm, bn, uc, a_c, AP_Q, 7, 0.092, 5, False)

# ----------------------------------------------------------------------------
# 左右對稱部位
# ----------------------------------------------------------------------------
FOOT = load('foot')
BOOT = load('boot')
BRACER = load('bracer')
SLEEVE = [(SH - 0.065, 0.057, 0.035), (EL - 0.050, 0.062, 0.055), (EL, 0.060, 0.065), (0.540, 0.062, 0.075),
          (0.575, 0.058, 0.065), (0.598, 0.0490, 0.020), (0.612, 0.0440, 0.0)]                        # (x, 半徑, 皺褶量)
ARMWRAP = [(0.588, 0.0480), (0.620, 0.0455), (0.660, 0.0395), (0.700, 0.0330), (0.720, 0.0305)]
TROUSER_R = [(0.96, 0.090, 0.0, 0.03), (0.80, 0.099, 0.0, 0.06), (0.62, 0.098, -0.004, 0.085), (0.52, 0.096, -0.006, 0.10),
             (0.46, 0.098, -0.004, 0.13), (0.425, 0.089, 0.002, 0.12), (0.400, 0.066, 0.006, 0.05), (0.385, 0.056, 0.006, 0.0)]
CALF = [(0.435, 0.049, 0.004), (0.400, 0.051, 0.006), (0.340, 0.057, 0.012), (0.280, 0.052, 0.011), (0.200, 0.042, 0.007),
        (0.140, 0.037, 0.004), (0.118, 0.0375, 0.003)]                                                # (z, 半徑, 中心 y)


def build_side(s):
    sfx = '.L' if s > 0 else '.R'
    mir = s < 0
    mx = MX(s)
    A = mx @ T(0, 0, AZ) @ Ry(90, 4)       # 手臂座標: local z = 沿手臂向外, local x = 向下, local y = 世界 y
    aw, lw = arm_w(sfx), leg_w(sfx)

    # --- 長袖 ---
    def S_sleeve(xa, xb):
        def S(u, v):
            th = 2 * pi * u
            x = xa + (xb - xa) * v
            r, amp = lerp_tab(SLEEVE, x)
            k = 1 + amp * folds(th, x * 2, 4, 1.3 * s) + 0.018 * sin(x * 70 + 2 * sin(th * 2)) * sstep(0.612, 0.585, x)
            return mx @ Vector((x, r * k * sin(th) * 1.02, AZ - 0.004 - r * k * cos(th)))
        return S
    sheet(part('UpperArm' + sfx, wfn=aw), S_sleeve(SH - 0.065, EL), 40, 26, 'robe' if s > 0 else 'robe_alt', closed_u=True)
    P = part('Forearm' + sfx, wfn=aw)
    sheet(P, S_sleeve(EL, 0.612), 40, 12, 'robe' if s > 0 else 'robe_alt', closed_u=True)

    def S_awrap(u, v):                                                                           # 束腕: 皮條螺旋纏繞
        th = 2 * pi * u
        x = 0.588 + (0.720 - 0.588) * v
        r = lerp_tab(ARMWRAP, x)[0]
        ph = (x / 0.022 + s * u) % 1.0
        k = 1 + 0.085 * (1 - ph) + 0.010 * sin(th * 5 + x * 60)
        return mx @ Vector((x, r * k * sin(th), AZ - r * k * cos(th)))
    sheet(P, S_awrap, 28, 48, 'awrap', closed_u=True)
    for xx in (0.606, 0.700):                                                                    # 兩端的繫繩
        r = lerp_tab(ARMWRAP, xx)[0] + 0.0045
        tube(P, [mx @ Vector((xx + 0.002 * sin(2 * a), r * sin(a), AZ - r * cos(a))) for a in [2 * pi * k / 16 for k in range(16)]],
             0.0022, 'wcord', seg=5, closed=True)
    add_mesh(P, ARM, 'skin', fmask=_ac[:, 0] >= 0.655, mirror=mir)

    # --- 披膊: 四排甲片, 外圈包邊 ---
    P = part('Pauldron' + sfx, 'pauldron' + sfx)
    z0, z1 = SH - 0.034, SH + 0.170

    def S_p(u, v, r0=0.0665):
        t = radians(92 + 176 * u)
        r = r0 + 0.008 * v
        return A @ Vector((r * cos(t), r * sin(t) * 1.04, z0 + (z1 - z0) * v))
    loft(P, [(0, 0, z0, 0.0645, 0.0675), (0, 0, z1, 0.0725, 0.0755)], 'lacing', seg=14, M=A, a0=radians(92), a1=radians(268))
    lamellar(P, S_p, 0, 1, 5, 0, 1, 4, lambda c: Vector((c.x, 0, AZ)), **LAM)
    for path in ([(0.0, k / 10) for k in range(11)], [(1.0, k / 10) for k in range(11)], [(k / 14, 0.0) for k in range(15)],
                 [(k / 14, 1.0) for k in range(15)]):
        pts = [S_p(u, v, 0.0770) for u, v in path]
        bound_strap(P, pts, [(q - Vector((q.x, 0, AZ))).normalized() for q in pts], 0.014, 0.005, 'bz_rim')

    build_hands(s)

    # --- 護臂 (銳士): 皮護臂套在束腕外 ---
    P = part('QinBracer' + sfx, wfn=aw)
    add_mesh(P, BRACER, 'bz1', mats=['bz1', 'bz_rim'], mirror=mir)

    # --- 寬褲, 褲腳收進行縢 ---
    def S_trouser(z_a, z_b):
        def S(u, v):
            th = 2 * pi * u
            z = z_a + (z_b - z_a) * v
            r, cy, amp = lerp_tab(TROUSER_R, z)
            k = 1 + amp * folds(th, z, 5, 2.0 * s) + 0.018 * sin(z * 85 + 3 * sin(th * 2 + s)) * sstep(0.60, 0.50, z)
            return mx @ Vector((HIPX + r * k * cos(th), cy + r * 1.05 * k * sin(th), z))
        return S
    sheet(part('Thigh' + sfx, wfn=lw), S_trouser(0.96, KNEEZ), 36, 40, 'trous', closed_u=True)
    P = part('Shin' + sfx, wfn=lw)
    sheet(P, S_trouser(KNEEZ, 0.385), 36, 16, 'trous', closed_u=True)

    def S_lwrap(u, v):                                                                           # 行縢: 布條由踝往上螺旋纏到膝下
        th = 2 * pi * u
        z = 0.435 + (0.118 - 0.435) * v
        r, cy = lerp_tab(CALF, z)
        ph = (z / 0.040 - s * u) % 1.0
        k = 1 + 0.070 * ph + 0.010 * sin(th * 4 + z * 40)
        return mx @ Vector((HIPX + r * k * cos(th), cy + r * 1.03 * k * sin(th), z))
    P = part('Wrap' + sfx, wfn=lw)
    sheet(P, S_lwrap, 28, 80, 'wrap', closed_u=True)
    for hand in (1, -1):                                                                         # 交叉纏在綁腿外的細繩
        pts = []
        for k in range(49):
            t = k / 48
            z = 0.415 + (0.135 - 0.415) * t
            r, cy = lerp_tab(CALF, z)
            th = -pi / 2 + hand * 2 * pi * 1.5 * t
            pts.append(mx @ Vector((HIPX + (r * 1.075 + 0.0030) * cos(th), cy + (r * 1.105 + 0.0030) * sin(th), z)))
        tube(P, pts, 0.0021, 'wcord', seg=5)
    tube(P, [mx @ Vector((HIPX + 0.0545 * cos(a), 0.006 + 0.0555 * sin(a), 0.418 + 0.003 * sin(2 * a))) for a in [2 * pi * k / 18 for k in range(18)]],
         0.0026, 'wcord', seg=5, closed=True)                                                    # 膝下的繫繩
    tube(P, [mx @ Vector((HIPX + 0.052, 0.006, 0.418)), mx @ Vector((HIPX + 0.062, 0.000, 0.398)), mx @ Vector((HIPX + 0.060, -0.004, 0.372))],
         [0.0026, 0.0024, 0.0016], 'wcord', seg=5)

    # --- 脛甲 (銳士): 直條甲片護住小腿正面與兩側, 三道皮帶繫在腿後 ---
    P = part('QinGreave' + sfx, 'shin' + sfx)

    def S_g(u, v, off=0.0085):
        z = 0.432 + (0.132 - 0.432) * v
        r, cy = lerp_tab(CALF, z)
        th = radians(-90 + (2 * u - 1) * 118)
        return mx @ Vector((HIPX + (r * 1.08 + off) * cos(th), cy + (r * 1.11 + off) * sin(th), z))
    sheet(P, lambda u, v: S_g(u, v, 0.006), 16, 10, 'lacing', thick=0.002 * s)
    lamellar(P, S_g, 0, 1, 7, 0, 1, 2, lambda c: Vector((mx.translation.x + s * HIPX, 0.008, c.z)), cords=False, mats=LAMS, th=0.0032, wf=0.56, hf=0.53)
    for vv in (0.06, 0.50, 0.94):
        pts = [S_g(k / 16, vv, 0.0135) for k in range(17)]
        ribbon(P, pts, [(q - Vector((q.x * 0 + s * HIPX, 0.008, q.z))).normalized() for q in pts], 0.020, 0.003, 'bz_rim')
        for k in (2, 8, 14):
            n = (pts[k] - Vector((s * HIPX, 0.008, pts[k].z))).normalized()
            stud(P, pts[k] + n * 0.0016, n, Vector((0, 0, 1)), 0.0034, 'stud')
        z = 0.432 + (0.132 - 0.432) * vv
        r, cy = lerp_tab(CALF, z)
        tube(P, [mx @ Vector((HIPX + (r * 1.08 + 0.004) * cos(a), cy + (r * 1.11 + 0.004) * sin(a), z)) for a in [radians(28 + 124 * k / 10) for k in range(11)]],
             [(0.0016, 0.0070)] * 11, 'bz_rim', seg=6, up=(0, 0, 1))

    # --- 赤腳穿草鞋 ---
    P = part('Foot' + sfx, wfn=lw)
    add_mesh(P, FOOT, 'skin', mats=['skin', 'straw'], mirror=mir)

    # --- 騎兵長靴 (取代綁腿與草鞋) ---
    P = part('CavBoot' + sfx, wfn=lw)
    add_mesh(P, BOOT, 'boot_l', mats=['boot_l', 'leather_dark'], mirror=mir)

    # --- 甲裙 ---
    build_tasset('Tasset' + sfx, s, SK_S, 3, 11, True)
    build_tasset('QinTasset' + sfx, s, SK_Q, 5, 11, False)


build_side(1)
build_side(-1)

# ----------------------------------------------------------------------------
# 裝備: 劍 / 箭箙
# ----------------------------------------------------------------------------
MS = sword_and_scabbard('scab_dark')
SWORD_MS = MS.copy()                          # 鞘的座標系 (拔出來的劍、空鞘要用)
P = part('Quiver_Strap', 'chest', 'Gear')
P.soft = torso_w                    # 背帶貼著身甲, 跟著一起動
quiver_strap(P, 'leather', 0.0165, flip=True)
P = part('Quiver', 'hips', 'Gear')                                                                   # 箭箙斜掛在右後腰
QT, QB = Vector((-0.262, 0.150, 1.085)), Vector((-0.085, 0.205, 0.775))
back_quiver(P, 'leather', ends=(QT, QB))
for q0, q1 in ((QT.lerp(QB, 0.10), Vector((-0.176, 0.118, 1.050))), (QT.lerp(QB, 0.55), Vector((-0.120, 0.150, 1.030)))):   # 掛在腰帶上的兩條短帶
    tube(P, [q0 + Vector((0, -0.045, 0.010)), q0.lerp(q1, 0.5) + Vector((0, -0.020, 0.0)), q1], [(0.0022, 0.0090)] * 3, 'leather', seg=6,
         up=(0, 1, 0))

# 騎兵的弓囊: 斜掛在左腰後側, 上了弦的弓插在裡面, 露出上半截
P = part('CavBowcase', 'hips', 'Gear')
BC0, BC1 = Vector((0.170, 0.235, 0.640)), Vector((0.268, 0.085, 1.100))                              # 囊底 / 囊口
MBC = frame(BC0, BC1 - BC0, (1, 0.6, 0))                                                             # local z = 往囊口, local y = 弓弦那一側
BCL = (BC1 - BC0).length
loft(P, [(0, 0.010, 0.0, 0.010, 0.024), (0, 0.016, 0.03, 0.016, 0.040), (0, 0.040, BCL * 0.45, 0.021, 0.074), (0, 0.066, BCL * 0.86, 0.023, 0.108),
         (0, 0.072, BCL, 0.024, 0.116), (0, 0.072, BCL - 0.004, 0.019, 0.110), (0, 0.066, BCL * 0.80, 0.017, 0.098)], 'case_l', seg=24, M=MBC, n=2.6)
for z in (BCL * 0.30, BCL * 0.92):
    rx, ry, cy = lerp_tab([(0.0, 0.012, 0.028, 0.010), (BCL * 0.45, 0.0225, 0.0760, 0.040), (BCL * 0.86, 0.0245, 0.110, 0.066), (BCL, 0.0255, 0.118, 0.072)], z)
    band(P, (0, cy), z - 0.010, z + 0.010, rx, ry, 'leather_dark', M=MBC, seg=24, n=2.6)
bow(P, MBC @ T(0, 0.012, BCL * 0.78) @ Rz(0, 4), length=1.20)
for q0, q1 in ((BC1.lerp(BC0, 0.06), Vector((0.176, 0.060, 1.040))), (BC1.lerp(BC0, 0.42), Vector((0.150, 0.110, 1.030)))):   # 掛在腰帶上的兩條帶
    tube(P, [q0 + Vector((-0.020, 0, 0.0)), q0.lerp(q1, 0.5), q1], [(0.0022, 0.0090)] * 3, 'leather', seg=6, up=(0, 1, 0))

# ----------------------------------------------------------------------------
# 武器 (各自是獨立部件; 握把中心在 prop 骨的握點)
# ----------------------------------------------------------------------------
MR = T(G_R) @ Rx(90, 4)                    # 右手: local z = 前端, local y = 世界 z (橫刃方向), local x = 世界 x
SR = GRIP_R - 0.001


def wrap_cord(P, M, z, n=4, r=SR + 0.0018, m='leather_dark'):
    for k in range(n):
        zz = z - 0.008 + k * 0.0052
        tube(P, [M @ Vector((r * cos(a), r * sin(a), zz + 0.0026 * a / pi)) for a in [2 * pi * q / 12 for q in range(13)]], 0.0024, m, seg=5)


def pole(P, M, butt, top, bands=()):
    loft(P, [(0, 0, -butt + 0.06, SR, SR), (0, 0, top, SR - 0.001, SR - 0.001)], 'wood', seg=16, M=M)
    loft(P, [(0, 0, -butt, 0.004, 0.004), (0, 0, -butt + 0.05, SR + 0.002, SR + 0.002), (0, 0, -butt + 0.085, SR + 0.0025, SR + 0.0025),
             (0, 0, -butt + 0.09, SR + 0.0005, SR + 0.0005)], 'bronze', seg=16, M=M)                 # 鐏
    for z in bands:
        loft(P, [(0, 0, z - 0.016, SR + 0.0004, SR + 0.0004), (0, 0, z - 0.013, SR + 0.0026, SR + 0.0026), (0, 0, z + 0.013, SR + 0.0026, SR + 0.0026),
                 (0, 0, z + 0.016, SR + 0.0004, SR + 0.0004)], 'bronze', seg=16, M=M, caps=(False, False))


# --- 長戟: 矛頭 + 橫出的戟枝, 全長約 2.3 公尺 ---
P = part('Long_Ji', 'prop.R', 'Weapons')
TOP = 2.02 - POLE_BUTT
pole(P, MR, POLE_BUTT, TOP, bands=(TOP - 0.50, TOP - 0.86))
loft(P, [(0, 0, TOP - 0.150, SR + 0.0005, SR + 0.0005), (0, 0, TOP - 0.145, SR + 0.0032, SR + 0.0032), (0, 0, TOP - 0.010, SR + 0.0026, SR + 0.0026),
         (0, 0, TOP + 0.050, 0.0105, 0.0105)], 'bronze_g', seg=16, M=MR)                             # 骹
loft(P, [(0, 0, TOP + 0.040, 0.0055, 0.0100), (0, 0, TOP + 0.095, 0.0058, 0.0250), (0, 0, TOP + 0.190, 0.0044, 0.0180),
         (0, 0, TOP + 0.300, 0.0012, 0.0025)], 'bronze_g', seg=8, M=MR, n=1.0, smooth=False)         # 刺
JZ = TOP - 0.070
MB = MR @ T(0, 0, JZ) @ Rx(-91, 4)                                                                   # 戟枝: 橫出
loft(P, [(0, 0, -0.085, 0.0030, 0.0110), (0, 0, -0.022, 0.0040, 0.0190), (0, 0, 0.022, 0.0050, 0.0270),
         (0, -0.004, 0.110, 0.0048, 0.0250), (0, -0.002, 0.210, 0.0036, 0.0185), (0, 0.004, 0.275, 0.0012, 0.0028)],
     'bronze_g', seg=8, M=MB, n=1.0, smooth=False)
loft(P, [(0, 0.020, JZ - 0.125, 0.002, 0.004), (0, 0.020, JZ - 0.100, 0.003, 0.008), (0, 0.020, JZ - 0.018, 0.003, 0.008)],
     'bronze_g', seg=8, M=MR, n=1.0, smooth=False)                                                   # 胡
for z in (TOP - 0.175, TOP - 0.215):
    wrap_cord(P, MR, z)

# --- 長柄戈 (盾兵) ---
P = part('Ge_Long', 'prop.R', 'Weapons')
GTOP = 1.90 - POLE_BUTT
pole(P, MR, POLE_BUTT, GTOP, bands=(GTOP - 0.30,))
loft(P, [(0, 0, GTOP - 0.012, SR + 0.0004, SR + 0.0004), (0, 0, GTOP - 0.008, SR + 0.0030, SR + 0.0030), (0, 0, GTOP + 0.030, SR + 0.0026, SR + 0.0026),
         (0, 0, GTOP + 0.040, SR - 0.003, SR - 0.003)], 'bronze_g', seg=16, M=MR)                    # 柄頂的銅帽
GZ = GTOP - 0.085
MB = MR @ T(0, 0, GZ) @ Rx(-96, 4)                                                                   # 援: 橫出, 略上翹
loft(P, [(0, 0, -0.090, 0.0030, 0.0180), (0, 0, -0.022, 0.0040, 0.0230), (0, 0, 0.022, 0.0052, 0.0330),
         (0, -0.004, 0.110, 0.0050, 0.0320), (0, -0.002, 0.215, 0.0040, 0.0240), (0, 0.006, 0.285, 0.0012, 0.0030)],
     'bronze_g', seg=8, M=MB, n=1.0, smooth=False)
loft(P, [(0, 0.022, GZ - 0.170, 0.002, 0.004), (0, 0.022, GZ - 0.135, 0.003, 0.010), (0, 0.022, GZ - 0.020, 0.003, 0.012)],
     'bronze_g', seg=8, M=MR, n=1.0, smooth=False)                                                   # 胡
for z in (GZ - 0.150, GZ - 0.105, GZ - 0.060, GZ + 0.050):
    wrap_cord(P, MR, z)

# --- 銳士的青銅長劍 ---
P = part('Long_Sword', 'prop.R', 'Weapons')
BL = SWORD_LEN - 0.006
loft(P, [(0, 0, 0.066, 0.0046, 0.0290), (0, 0, BL * 0.55, 0.0042, 0.0255), (0, 0, BL - 0.110, 0.0034, 0.0215), (0, 0, BL - 0.035, 0.0020, 0.0120),
         (0, 0, BL, 0.0006, 0.0012)], 'gold_b', seg=8, M=MR, n=1.0, smooth=False)                    # 劍身 (菱形截面, 中脊)
loft(P, [(0, 0, 0.046, 0.0100, 0.0300), (0, 0, 0.056, 0.0125, 0.0470), (0, 0, 0.068, 0.0110, 0.0340)], 'bronze', seg=12, M=MR, n=1.4, smooth=False)   # 劍格
loft(P, [(0, 0, 0.046, 0.0105, 0.0125), (0, 0, -0.100, 0.0100, 0.0120)], 'leather_dark', seg=14, M=MR)
for k in range(24):                                                                                  # 緱
    z = 0.040 - k * 0.0058
    band(P, (0, 0), z - 0.0022, z + 0.0022, 0.0114, 0.0134, 'cord', M=MR, seg=14)
for z in (-0.020, -0.060):                                                                           # 莖上的兩道箍
    band(P, (0, 0), z - 0.0035, z + 0.0035, 0.0135, 0.0155, 'bronze', M=MR, seg=14)
loft(P, [(0, 0, -0.100, 0.0120, 0.0140), (0, 0, -0.107, 0.0240, 0.0260), (0, 0, -0.118, 0.0230, 0.0250), (0, 0, -0.121, 0.0140, 0.0160)],
     'bronze', seg=20, M=MR)                                                                         # 劍首

# --- 騎兵的矛 ---
P = part('Spear', 'prop.R', 'Weapons')
STOP = 1.98 - POLE_BUTT
pole(P, MR, POLE_BUTT, STOP, bands=(STOP - 0.42,))
loft(P, [(0, 0, STOP - 0.130, SR + 0.0005, SR + 0.0005), (0, 0, STOP - 0.125, SR + 0.0032, SR + 0.0032), (0, 0, STOP - 0.010, SR + 0.0026, SR + 0.0026),
         (0, 0, STOP + 0.060, 0.0100, 0.0100)], 'bronze_g', seg=16, M=MR)                            # 骹
loft(P, [(0, 0, STOP + 0.045, 0.0055, 0.0100), (0, 0, STOP + 0.110, 0.0062, 0.0270), (0, 0, STOP + 0.230, 0.0046, 0.0195),
         (0, 0, STOP + 0.350, 0.0012, 0.0025)], 'bronze_g', seg=8, M=MR, n=1.0, smooth=False)        # 矛葉
wrap_cord(P, MR, STOP - 0.155)

# --- 弩 / 弓 ---
P = part('Crossbow', 'prop.R', 'Weapons')
MC = Matrix(((0, 1, 0), (0, 0, -1), (-1, 0, 0))).to_4x4()   # 欄: X=(0,0,-1) Y=(1,0,0) Z=(0,-1,0)
MC.translation = G_R
crossbow(P, MC, bolt=False)
P = part('Bow', 'prop.L', 'Weapons')
bow(P, BOW_GRIP)

# --- 大盾 (prop.L): 設計座標 x = 橫, y = 上, z = 盾面朝外; 握把在原點 ---
P = part('Shield', 'prop.L', 'Weapons')
MSH = Matrix(((0, 0, 1), (1, 0, 0), (0, 1, 0))).to_4x4()    # 欄: X=(0,1,0) Y=(0,0,1) Z=(1,0,0)
MSH.translation = G_L
SW, SHH, SCH, SRC = 0.250, 0.520, 0.075, 0.46               # 半寬 / 半高 / 削角 / 橫向弧面半徑
SC = Vector((0.030, 0.060, 0.072))                          # 盾心相對握把


def sh_hw(v):
    return SW - max(0.0, abs(v) - (SHH - SCH))


def sh_pt(u, v, lift=0.0):
    """盾面上的點 (u 橫, v 高) -> 世界"""
    return MSH @ (SC + Vector((u, v, math.sqrt(SRC * SRC - u * u) - SRC + lift)))


def sh_nrm(u, v):
    return (MSH.to_3x3() @ Vector((u, 0, math.sqrt(SRC * SRC - u * u)))).normalized()


def sh_line(pts2, width, mat_name, lift=0.0018, thick=0.0022, step=0.012):
    out = []
    for (u0, v0), (u1, v1) in zip(pts2, pts2[1:]):
        n = max(1, int(math.hypot(u1 - u0, v1 - v0) / step))
        out += [(u0 + (u1 - u0) * k / n, v0 + (v1 - v0) * k / n) for k in range(n)]
    out.append(pts2[-1])
    ribbon(P, [sh_pt(u, v, lift) for u, v in out], [sh_nrm(u, v) for u, v in out], width, thick, mat_name)


sheet(P, lambda a, b: sh_pt((2 * a - 1) * sh_hw((2 * b - 1) * SHH), (2 * b - 1) * SHH), 18, 44, 'lacq_red', thick=-0.004)
sheet(P, lambda a, b: sh_pt((2 * a - 1) * (sh_hw((2 * b - 1) * SHH) - 0.004), (2 * b - 1) * (SHH - 0.004), -0.0125), 18, 44, 'plank', thick=0.0085)
OUTL = [(-SW, -(SHH - SCH)), (-SW, SHH - SCH), (-(SW - SCH), SHH), (SW - SCH, SHH), (SW, SHH - SCH), (SW, -(SHH - SCH)), (SW - SCH, -SHH),
        (-(SW - SCH), -SHH), (-SW, -(SHH - SCH))]
rim = []
for (u0, v0), (u1, v1) in zip(OUTL, OUTL[1:]):
    n = max(1, int(math.hypot(u1 - u0, v1 - v0) / 0.02))
    rim += [sh_pt(u0 + (u1 - u0) * k / n, v0 + (v1 - v0) * k / n, -0.006) for k in range(n)]
tube(P, rim, [(0.0090, 0.0075)] * len(rim), 'bronze', seg=8, closed=True, up=tuple(MSH.to_3x3() @ Vector((0, 0, 1))))   # 包邊的銅條
for su in (1, -1):                                                                                   # 四角的銅包角
    for sv in (1, -1):
        def S_c(a, b, su=su, sv=sv):
            v = sv * (SHH - 0.004 - 0.105 * b)
            u = su * (sh_hw(v) - 0.004 - 0.100 * a * (1 - 0.55 * b))
            return sh_pt(u, v, 0.0012)
        sheet(P, S_c, 5, 6, 'bronze', thick=0.0020 * su * sv)
        for a, b in ((0.25, 0.25), (0.75, 0.15), (0.20, 0.80)):
            q = S_c(a, b)
            stud(P, q + sh_nrm(0, 0) * 0.002, sh_nrm(0, 0), MSH.to_3x3() @ Vector((0, 1, 0)), 0.0045, 'bronze')
sh_line([(-0.190, -0.385), (-0.190, 0.385), (0.190, 0.385), (0.190, -0.385), (-0.190, -0.385)], 0.012, 'lacq_blk')   # 內框
for sv in (1, -1):                                                                                   # 上下各一組回旋的雲雷紋
    c = 0.245 * sv
    for sg in (1, -1):
        hook = [(-0.130, 0.105), (0.130, 0.105), (0.130, 0.020), (0.030, 0.020), (0.030, 0.062), (0.085, 0.062)]
        sh_line([(sg * a, c + sg * sv * b) for a, b in hook], 0.024, 'lacq_blk')
    sh_line([(-0.130, c + sv * 0.105), (-0.130, c - sv * 0.030)], 0.024, 'lacq_blk')
    sh_line([(0.130, c - sv * 0.105), (0.130, c + sv * 0.030)], 0.024, 'lacq_blk')
MBOSS = MSH @ T(SC)
loft(P, [(0, 0, -0.002, 0.070, 0.070), (0, 0, 0.004, 0.068, 0.068), (0, 0, 0.007, 0.060, 0.060)], 'bronze', seg=28, M=MBOSS)   # 盾心的銅泡
sphere(P, (0, 0, 0.004), 0.050, 'bronze', seg=20, rings=9, scale=(1, 1, 0.55), M=MBOSS)
sphere(P, (0, 0, 0.030), 0.012, 'bronze', seg=10, rings=6, M=MBOSS)
for k in range(8):
    a = 2 * pi * k / 8
    stud(P, MBOSS @ Vector((0.060 * cos(a), 0.060 * sin(a), 0.007)), sh_nrm(0, 0), MSH.to_3x3() @ Vector((0, 1, 0)), 0.0040, 'bronze')
BK = -0.0215                                                                                         # 盾背
for v in (-0.30, 0.34):                                                                              # 兩道橫木
    pts = [sh_pt(-0.215 + 0.43 * k / 10, v, BK) for k in range(11)]
    ribbon(P, pts, [-sh_nrm(-0.215 + 0.43 * k / 10, v) for k in range(11)], 0.034, 0.010, 'wood_dark')
    for k in (1, 5, 9):
        stud(P, pts[k] - sh_nrm(0, 0) * 0.011, -sh_nrm(0, 0), MSH.to_3x3() @ Vector((0, 1, 0)), 0.0042, 'bronze')
for u in (-0.085, 0.085):                                                                            # 木板的拼縫
    pts = [sh_pt(u, -0.50 + 1.0 * k / 12, BK + 0.0006) for k in range(13)]
    ribbon(P, pts, [-sh_nrm(u, 0)] * 13, 0.004, 0.0012, 'wood_dark')
loft(P, [(0, 0, -0.085, 0.0150, 0.0150), (0, 0, 0.085, 0.0150, 0.0150)], 'wood', seg=12, M=MSH @ Ry(90, 4))   # 握把
for u in (-0.085, 0.085):
    q0, q1 = MSH @ Vector((u, 0, 0)), sh_pt(SC.x * 0 + u, -SC.y + SC.y, BK)
    tube(P, [q0, MSH @ Vector((u * 1.15, 0, 0.5 * (SC.z + BK))), MSH @ Vector((u * 1.15, 0, SC.z + BK + 0.004))], 0.0085, 'wood_dark', seg=8)
strap = [MSH @ (Vector((-0.11, 0.215, SC.z + BK + 0.002))), MSH @ Vector((-0.06, 0.215, 0.012)), MSH @ Vector((0.0, 0.215, -0.006)),
         MSH @ Vector((0.07, 0.215, 0.012)), MSH @ Vector((0.13, 0.215, SC.z + BK + 0.002))]         # 套前臂的皮帶
ribbon(P, strap, [MSH.to_3x3() @ Vector((0, 0, -1))] * 5, 0.036, 0.004, 'leather')

exec(open(os.path.join(OUT_DIR, 'zhao_parts.py'), encoding='utf-8').read())       # 趙國胡服騎射的零件 (Zhao*)
exec(open(os.path.join(OUT_DIR, 'qi_parts.py'), encoding='utf-8').read())         # 齊國技擊的零件 (Jiji*, Ji_Cross) 與換色表
exec(open(os.path.join(OUT_DIR, 'chu_parts.py'), encoding='utf-8').read())        # 楚國犀甲兵的零件 (Chu*, Ji_Yue) 與換色表
exec(open(os.path.join(OUT_DIR, 'qi_lan_parts.py'), encoding='utf-8').read())     # 齊國技擊藍袍版的零件 (JijiLan*, Ji_Duan) 與換色表
exec(open(os.path.join(OUT_DIR, 'han_parts.py'), encoding='utf-8').read())        # 韓國勁弩的零件 (Jinnu*, Jin_Nu) 與換色表
exec(open(os.path.join(OUT_DIR, 'yan_parts.py'), encoding='utf-8').read())        # 燕國北騎的零件 (Yan*) 與換色表
exec(open(os.path.join(OUT_DIR, 'jiang_parts.py'), encoding='utf-8').read())      # 主將、主將騎兵、秦銳士新版的零件 (Jiang*, Weiqi*, Ruishi*) 與換色表
exec(open(os.path.join(OUT_DIR, 'projectiles.py'), encoding='utf-8').read())      # 獨立的箭與弩矢 (Arrow, Bolt)
exec(open(os.path.join(OUT_DIR, 'ruishi_sword.py'), encoding='utf-8').read())     # 秦銳士的雙手長劍與鞘: 形狀和材質
for _n, (_c, _r, _m) in RS_COLOR.items():
    mat(_n, _c, _r, _m)
for _n, _b, _M, _f in (('Ruishi_Sword', 'prop.R', MR, rs_sword), ('Ruishi_Sword_Far', 'prop.R', MR, rs_sword_far),                  # Far: 遊戲 16 公尺外用的簡化版
                       ('Ruishi_Scabbard', 'scabbard', SWORD_MS, rs_scabbard), ('Ruishi_Scabbard_Far', 'scabbard', SWORD_MS, rs_scabbard_far)):
    P = part(_n, _b, 'Weapons')
    _v, _q = rs_join(_f())
    _v = [P.bm.verts.new(_M @ Vector(q)) for q in _v]
    for _m, _i in _q:
        _finish(P, [P.bm.faces.new([_v[k] for k in _i])], _m, False)

# ----------------------------------------------------------------------------
# 兵種組成
# ----------------------------------------------------------------------------
OPTIONAL = ('Hair', 'Helmet', 'Pauldron', 'Quiver', 'Qin', 'Cav', 'Zhao', 'Jiji', 'Chu', 'Jinnu', 'Yan', 'Jiang', 'Weiqi', 'Ruishi')
WEAPONS = ('Long_Ji', 'Ge_Long', 'Long_Sword', 'Spear', 'Crossbow', 'Bow', 'Shield', 'Sword', 'Ji_Cross', 'Ji_Yue', 'Ji_Duan', 'Jin_Nu', 'Mao_Ying', 'Pi_Chang', 'Arrow', 'Bolt',
           'Crossbow_Back', 'Jin_Nu_Back', 'Scabbard_Empty', 'Sword_Hand', 'Ruishi_Sword', 'Ruishi_Sword_Far', 'Ruishi_Scabbard', 'Ruishi_Scabbard_Far')
PB = (POLE_BUTT, 0.0)                         # 長柄: 握點到鐏的長度 (走跑時鐏不穿地)
UNITS = {
    'nu_bing': dict(prefix='NuBing', parts=('Hair', 'Quiver'), weapons=('Crossbow',), ready=pose_nu, swing=(18.0, 5.0), drop=(None, 90)),
    'gong_bing': dict(prefix='GongBing', parts=('Hair', 'Quiver'), weapons=('Bow',), ready=pose_bow, swing=(6.0, 20.0), drop=(0, None)),
    'chang_ji': dict(prefix='ChangJi', parts=('Helmet', 'Pauldron'), weapons=('Long_Ji',), ready=pose_pole, drop=(None, 90), ends=(None, PB)),
    'dun_bing': dict(prefix='DunBing', parts=('Helmet', 'Pauldron'), weapons=('Ge_Long', 'Shield'), ready=lambda: pose_shield(pose_pole()),
                     swing=(3.0, 4.0), drop=(90, 90), ends=(None, PB)),
    'qin_ruishi': dict(prefix='QinRuishi', parts=('Helmet', 'Pauldron', 'Qin'), minus=('Tasset', 'Flap'), weapons=('Long_Sword',), ready=pose_sword,
                       drop=(None, 90), ends=(None, (0.13, SWORD_LEN))),
    'zhong_qibing': dict(prefix='ZhongQibing', parts=('Helmet', 'Pauldron', 'QinBracer', 'Cav', 'Quiver'), minus=('Quiver_Strap', 'Foot', 'Wrap'),
                         weapons=('Spear',), ready=pose_pole, drop=(None, 90), ends=(None, PB)),
    'zhao_qishe': dict(prefix='ZhaoQishe', parts=('Zhao', 'QinBracer', 'CavBoot', 'Quiver'),
                       minus=('Torso', 'Tasset', 'Flap', 'Quiver_Strap', 'Foot', 'Wrap'), weapons=('Bow',), ready=pose_bow, swing=(6.0, 20.0), drop=(0, None)),
    'qi_jiji': dict(prefix='QiJiji', parts=('Helmet', 'Pauldron', 'Quiver', 'Jiji'), minus=('JijiLan',), weapons=('Ji_Cross',), ready=pose_pole, palette='qi',
                    drop=(None, 90), ends=(None, PB)),
    'chu_xijia': dict(prefix='ChuXijia', parts=('Helmet', 'Pauldron', 'Qin', 'Chu'), minus=('Tasset', 'Flap', 'QinBrow', 'QinCollar'),
                      weapons=('Ji_Yue',), ready=pose_pole, palette='chu', drop=(None, 90), ends=(None, PB)),
    'qi_jiji_lan': dict(prefix='QiJijiLan', parts=('Pauldron', 'Quiver', 'QinBracer', 'JijiLan'), minus=('Pauldron.R', 'Tasset', 'Flap'),
                        weapons=('Ji_Duan',), ready=pose_pole, palette='qilan', drop=(None, 90), ends=(None, PB)),
    'han_jinnu': dict(prefix='HanJinnu', parts=('Pauldron', 'Quiver_Strap', 'QinBracer', 'Jinnu'), minus=('Foot',),
                      weapons=('Jin_Nu',), ready=pose_nu, swing=(18.0, 5.0), drop=(None, 90), palette='han'),
    'yan_beiqi': dict(prefix='YanBeiqi', parts=('Yan', 'QinBracer', 'CavBoot', 'Quiver'), minus=('Tasset', 'Flap', 'Quiver_Strap', 'Foot', 'Wrap'),
                      weapons=('Bow',), ready=pose_bow, swing=(6.0, 20.0), drop=(0, None), palette='yan'),
    'zhu_jiang': dict(prefix='ZhuJiang', parts=('Helmet', 'Pauldron', 'QinBracer', 'CavBoot', 'Jiang'), minus=('Foot', 'Wrap'),
                      weapons=('Mao_Ying',), ready=pose_pole, palette='jiang', drop=(None, 90), ends=(None, PB)),
    'jiang_qibing': dict(prefix='JiangQibing', parts=('Helmet', 'Pauldron', 'QinBracer', 'Cav', 'Quiver', 'JiangScarf', 'Weiqi'),
                         minus=('Quiver_Strap', 'Foot', 'Wrap'), weapons=('Mao_Ying',), ready=pose_pole, palette='weiqi', drop=(None, 90), ends=(None, PB)),
    'qin_ruishi_hei': dict(prefix='QinRuishiHei', parts=('Pauldron', 'QinBracer', 'JinnuShoe', 'Ruishi'), minus=('Foot',),
                           weapons=('Pi_Chang',), ready=pose_pole, palette='hei', drop=(None, 90), ends=(None, PB)),
}


def base_name(o):
    return o.name.split('.')[0]


def unit_objects(u, weapons=True):
    spec = UNITS[u]
    out = []
    for o in bpy.data.objects:
        if o.type != 'MESH':
            continue
        b = base_name(o)
        if b.startswith('Head_') and b[5:] not in core.UNIT_FACES[u]:
            continue
        if b in WEAPONS:
            if weapons and (b in spec['weapons'] or b == 'Sword'):
                out.append(o)
        elif o.name.startswith(spec.get('minus', ('\0',))):
            continue
        elif not b.startswith(OPTIONAL) or b.startswith(spec['parts']):
            out.append(o)
    return out


def unit_actions(u):
    """清掉現有動作, 換成這個兵種的一套 (站姿、共用動作、各自的攻擊動作)"""
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    ready = UNITS[u]['ready']()
    common_actions(ready, UNITS[u].get('swing', (20.0, 4.0)), UNITS[u].get('drop', (None, None)), UNITS[u].get('ends', (None, None)))
    if u in ('chang_ji', 'dun_bing', 'qi_jiji', 'chu_xijia', 'qi_jiji_lan', 'qin_ruishi_hei'):
        hit, wind = mirror_pose(pose_strike_hit()), mirror_pose(pose_strike_windup())
        if u == 'dun_bing':
            hit, wind = pose_shield(hit), pose_shield(wind)
        make_action('Strike_Ge' if u == 'dun_bing' else 'Strike_Ji', [(1, ready), (10, wind), (15, hit), (20, hit), (32, ready)])
    elif u == 'qin_ruishi':
        hit, wind = mirror_pose(pose_strike_hit()), mirror_pose(pose_strike_windup())
        make_action('Slash', [(1, ready), (10, wind), (15, hit), (20, hit), (32, ready)])
    elif u in ('nu_bing', 'han_jinnu'):
        make_action('Aim_Crossbow', [(1, ready), (14, pose_nu_aim()), (30, pose_nu_aim())])
    elif u in ('zhong_qibing', 'zhu_jiang', 'jiang_qibing'):
        ride = pose_ride()
        thrust = dict(ride)
        arm_pose(thrust, -1, (-0.25, -0.55, -0.80), (-0.10, -1.0, 0.05), (0.05, -1, -0.12))
        back = dict(ride)
        arm_pose(back, -1, (-0.35, 0.45, -0.80), (-0.15, -0.80, 0.55), (0.05, -1, -0.10))
        make_action('Ride', [(1, ride)])                                                   # 騎姿 (骨架原點 = 鞍上的坐點)
        make_action('Ride_Thrust', [(1, ride), (8, back), (13, thrust), (18, thrust), (30, ride)])
        hit, wind = mirror_pose(pose_strike_hit()), mirror_pose(pose_strike_windup())
        make_action('Strike_Spear', [(1, ready), (10, wind), (15, hit), (20, hit), (32, ready)])
    elif u == 'gong_bing':
        make_action('Aim_Bow', [(1, ready), (14, pose_bow(True)), (30, pose_bow(True))])
    elif u in ('zhao_qishe', 'yan_beiqi'):
        make_action('Aim_Bow', [(1, ready), (14, pose_bow(True)), (30, pose_bow(True))])
        ride, aim = pose_ride_bow(), pose_ride_bow(True)
        make_action('Ride', [(1, ride)])                                                   # 騎姿: 左手提弓, 右手執韁
        make_action('Ride_Aim_Bow', [(1, ride), (14, aim), (30, aim)])                     # 騎射: 放開韁繩, 轉向左前方開弓
    core.arm.animation_data.action = bpy.data.actions['Stand_Ready']


build_rig('BuZu')
SHOW = os.environ.get('UNIT', 'chang_ji')
unit_actions(SHOW)
for _u, _spec in UNITS.items():                 # .blend 裡另存每個兵種的站姿, 方便切換檢視
    make_action('Ready_' + _u, [(1, _spec['ready']())])
make_action('Ride_Preview', [(1, pose_ride())])
make_action('Ride_Bow_Preview', [(1, pose_ride_bow())])
make_action('Ride_Aim_Preview', [(1, pose_ride_bow(True))])
core.arm.animation_data.action = bpy.data.actions['Stand_Ready']


def shade_bz():
    for n in ('bz1', 'bz2', 'bz3'):
        shade(n, var=0.30, nscale=70, bump=0.35, bscale=380, rvar=0.18, bevel=0.0012, island=0.14, dirt=0.40, ao=0.80,
              edge=((0.13, 0.07, 0.05), 0.4), coat=0.25)
    shade('bz_rim', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.7, edge=((0.24, 0.14, 0.08), 0.5))
    shade('bz_lace', var=0.22, nscale=60, bump=0.6, bscale=900, rvar=0.05, dirt=0.35, ao=0.5)
    shade('helm_d', var=0.32, nscale=30, bump=0.40, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.32, ao=0.7, edge=((0.22, 0.13, 0.08), 0.5))
    shade('belt', var=0.30, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.30, ao=0.7, edge=((0.40, 0.25, 0.13), 0.5))
    shade('awrap', var=0.30, nscale=30, bump=0.50, bscale=420, rvar=0.16, dirt=0.35, ao=0.7, edge=((0.22, 0.13, 0.07), 0.4))
    for n in ('robe', 'robe_col', 'robe_hem', 'robe_alt', 'robe_sk'):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80, ao=0.65, weave=260)
    shade('trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('wrap', var=0.16, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.25, mud=0.50, ao=0.70, weave=300)
    shade('wcord', var=0.20, nscale=60, bump=0.6, bscale=900, rvar=0.05, dirt=0.35, ao=0.5)
    shade('headband', var=0.18, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.20, ao=0.6, weave=320)
    shade('straw', var=0.30, nscale=90, bump=0.8, bscale=700, rvar=0.06, dirt=0.35, mud=0.55, ao=0.75)
    shade('stud', var=0.28, nscale=45, bump=0.25, bscale=300, rvar=0.16, ao=0.6, edge=((0.62, 0.44, 0.17), 0.7))
    shade('scab_dark', var=0.22, nscale=40, bump=0.1, bscale=400, rvar=0.12, bevel=0.001, dirt=0.3, ao=0.6, edge=((0.16, 0.10, 0.07), 0.5))
    shade('bronze_g', var=0.30, nscale=45, bump=0.20, bscale=420, rvar=0.20, bevel=0.0008, ao=0.5,
          second=((0.06, 0.16, 0.11), 0.80, 0.2, 0.55), edge=((0.50, 0.42, 0.22), 0.7))
    shade('gold_b', var=0.22, nscale=60, bump=0.10, bscale=600, rvar=0.14, bevel=0.0006, ao=0.4,
          second=((0.16, 0.13, 0.06), 0.55, 0.3, 0.22), edge=((0.75, 0.58, 0.26), 0.7))
    shade('lacq_red', var=0.22, nscale=18, bump=0.12, bscale=260, rvar=0.16, dirt=0.35, ao=0.6, coat=0.5, edge=((0.16, 0.05, 0.04), 0.35))
    shade('lacq_blk', var=0.20, nscale=30, bump=0.10, bscale=300, rvar=0.14, dirt=0.25, ao=0.5, coat=0.5)
    shade('boot_l', var=0.30, nscale=30, bump=0.50, bscale=420, rvar=0.16, dirt=0.35, mud=0.55, ao=0.7, edge=((0.24, 0.14, 0.08), 0.4))
    shade('case_l', var=0.30, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0015, dirt=0.30, ao=0.7, edge=((0.30, 0.18, 0.10), 0.5))
    shade('plank', var=0.30, nscale=8, bump=0.5, bscale=260, rvar=0.10, dirt=0.40, ao=0.7, stretch=(1.0, 0.10, 1.0))
    shade_zhao()
    shade_qi()
    shade_chu()
    shade_qilan()
    shade_han()
    shade_yan()
    shade_jiang()
    rs_shade()


core.BAKE_ALT = OPTIONAL + WEAPONS
core.BAKE_HIDE = {'BzQin': ('Tasset', 'Flap'), 'BzCav': ('Foot', 'Wrap'), 'BzZhao': ('Torso', 'Tasset', 'Flap'), 'BzJijiLan': ('Tasset', 'Flap'), 'BzJinnu': ('Foot',), 'BzYan': ('Tasset', 'Flap', 'Foot', 'Wrap'), 'BzJiang': ('Foot', 'Wrap'), 'BzWeiqi': ('Foot', 'Wrap'), 'BzRuishi': ('Foot',)}
set_atlas({
    'BzBody': (2048, ('UpperArm', 'Forearm', 'Hand', 'Fingers', 'Thumb', 'Thigh', 'Shin', 'Wrap', 'Foot', 'Hips_Belt')),
    'BzArmor': (4096, ('Torso', 'Tasset', 'Flap')),
    'BzGear': (2048, ('Hair', 'Quiver', 'Quiver_Strap', 'Scabbard')),
    'BzHeavy': (2048, ('Helmet', 'Pauldron')),
    'BzQin': (2048, ('Qin',)),
    'BzCav': (2048, ('Cav',)),
    'BzZhao': (4096, ('Zhao',)),
    'BzJiji': (1024, ('JijiPlume', 'JijiPouch', 'JijiBow')),
    'BzJijiLan': (2048, ('JijiLan',)),
    'BzChu': (2048, ('Chu',)),
    'BzPole': (2048, ('Long_Ji', 'Ge_Long', 'Long_Sword', 'Spear')),
    'BzJiCross': (1024, ('Ji_Cross',)),
    'BzJiYue': (1024, ('Ji_Yue',)),
    'BzJiDuan': (1024, ('Ji_Duan',)),
    'BzJinnu': (2048, ('Jinnu',)),
    'BzJinNu': (1024, ('Jin_Nu',)),
    'BzYan': (2048, ('Yan',)),
    'BzJiang': (4096, ('Jiang',)),
    'BzWeiqi': (1024, ('Weiqi',)),
    'BzRuishi': (2048, ('RuishiHair', 'RuishiCollar', 'RuishiBelt', 'RuishiWrap')),
    'BzRuishiJian': (1024, ('Ruishi_Sword$',)),        # 劍和鞘分開兩張: 放同一張的話, 後烘的會把邊緣塗到先烘的上面。Far 版只給遊戲轉檔用, 不必有貼圖
    'BzRuishiQiao': (1024, ('Ruishi_Scabbard$',)),
    'BzMaoYing': (1024, ('Mao_Ying',)),
    'BzPiChang': (1024, ('Pi_Chang',)),
    'BzArrow': (512, ('Arrow', 'Bolt')),
    'BzShield': (2048, ('Shield',)),
    'BzCrossbow': (1024, ('Crossbow',)),
    'Bow': (1024, ('Bow',)),                     # 弓和車兵共用
    'Sword': (1024, ('Sword',)),                 # 劍和魏武卒共用
})
core.PALETTES['qi'] = dict(remap=QI_REMAP, atlas={'BzBody': 'QiBody', 'BzArmor': 'QiArmor'})      # 齊: 袍褲換色, 只多兩張底色貼圖
core.PALETTES['chu'] = dict(remap=CHU_REMAP, kinds=('color', 'orm'),                                # 楚: 黑漆甲、鎏金包邊、朱袍; 漆面較亮, 連粗糙度一起重烘
                            atlas={'BzBody': 'ChuBody', 'BzArmor': 'ChuArmor', 'BzHeavy': 'ChuHeavy', 'BzQin': 'ChuQin'})
core.PALETTES['qilan'] = dict(remap=QILAN_REMAP, atlas={'BzBody': 'LanBody', 'BzArmor': 'LanArmor'})   # 齊 (藍袍版): 靛藍袍、絳紅右袖與領、藏青褲
core.PALETTES['han'] = dict(remap=HAN_REMAP, atlas={'BzBody': 'HanBody', 'BzArmor': 'HanArmor', 'BzHeavy': 'HanHeavy', 'BzQin': 'HanQin'})   # 韓: 藍灰袍、褐皮甲
core.PALETTES['yan'] = dict(remap=YAN_REMAP, atlas={'BzBody': 'YanBody', 'BzArmor': 'YanArmor'})      # 燕: 深灰袍、玄色褲
_JGA = {'BzHeavy': 'JiangHeavy', 'BzQin': 'JiangQin', 'BzCav': 'JiangCav'}                           # 黑甲的冑、披膊、護臂、靴: 三個兵種共用
core.PALETTES['jiang'] = dict(remap=JIANG_REMAP, atlas=dict(_JGA, BzBody='JiangBody', BzArmor='JiangArmor'))     # 主將: 玄袍朱襬、黑甲朱繩
core.PALETTES['weiqi'] = dict(remap=WEIQI_REMAP, atlas=dict(_JGA, BzBody='WeiqiBody', BzArmor='WeiqiArmor'))     # 主將騎兵: 暗紅袖、玄襬朱緣
core.PALETTES['hei'] = dict(remap=HEI_REMAP, atlas=dict(_JGA, BzBody='HeiBody', BzArmor='HeiArmor'))             # 秦銳士新版: 全身玄色
for _pal in core.PALETTES.values():             # 換色用的材質平常沒有物件在用, 標成保留才會存進 .blend
    for _n in _pal['remap'].values():
        bpy.data.materials[_n].use_fake_user = True


def melee_parts():
    """弩兵近戰用的擺法 (弩揹在背後、劍拔在手上)。都是現有零件的複製品, 平常隱藏:
    Crossbow_Back / Jin_Nu_Back  弩斜揹在背上 (chest 骨): 弩首朝右肩、弩尾朝左胯, 弩機朝外, 讓開右後腰的箭箙
    Scabbard_Empty               拔出劍以後的鞘 (scabbard 骨): 位置同 Scabbard, 鞘口是空的
    Sword_Hand                   腰上那把劍握在右手 (prop.R 骨)"""
    # 傾 = 弩首往右肩斜幾度, 仰 = 弩尾離背多幾度 (讓開臀和箭箙), 轉 = 右弓臂往後讓開箭箙幾度; 位置是疊起所有動作 (揮戟除外) 的
    # 輪廓以後, 從背後往前推到剛好不碰的地方
    for src, name, size, roll, lean, yaw, (x, y, z) in (('Crossbow', 'Crossbow_Back', 1.0, -30, 10, -10, (-0.090, 0.169, 1.460)),
                                                        ('Jin_Nu', 'Jin_Nu_Back', NUS, -25, 10, 0, (-0.090, 0.193, 1.460))):
        a = radians(roll)
        fz = Vector((sin(a), 0, cos(a)))                                                             # 弩首的方向
        fy = Vector((0, 1, 0))                                                                       # 弩面朝後
        R = Rz(yaw, 4) @ Rx(lean, 4) @ Matrix((fy.cross(fz), fy, fz)).transposed().to_4x4()
        M = T(x, y, z) @ R @ T(0, 0, -0.43 * size)                                                   # (x, y, z) = 弓臂中心
        core.recopy(src, name, 'chest', M @ MC.inverted())
    core.recopy('Sword', 'Sword_Hand', 'prop.R', core.arm_data.bones['prop.R'].matrix_local @ core.SWORD_HAND @ SWORD_MS.inverted())
    ob = core.recopy('Scabbard', 'Scabbard_Empty', 'scabbard', Matrix.Identity(4))
    me, ax = ob.data, SWORD_MS.to_3x3()
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active
    lip = min(bm.faces, key=lambda f: (ax.inverted() @ (f.calc_center_median() + core.arm_data.bones['scabbard'].head_local - SWORD_MS.translation)).z)     # 鞘口的平蓋
    assert len(lip.verts) == 16, len(lip.verts)
    ring, bronze = list(lip.verts), lip.material_index
    dark = next(i for i, m in enumerate(me.materials) if m.name.startswith('leather_dark'))
    spot = next(f for f in bm.faces if f.material_index == dark).loops[0][uv].uv.copy()
    mid = sum((v.co for v in ring), Vector()) / 16
    rows = [ring]
    for k, depth in ((0.80, 0.0), (0.72, 0.012), (0.70, 0.060)):
        rows.append([bm.verts.new(mid + (v.co - mid) * k + ax @ Vector((0, 0, depth))) for v in ring])
    luv = [l[uv].uv.copy() for l in lip.loops]
    bm.faces.remove(lip)
    for r, (a, b) in enumerate(zip(rows, rows[1:])):
        for i in range(16):
            j = (i + 1) % 16
            f = bm.faces.new((a[i], a[j], b[j], b[i]))
            f.material_index = dark if r else bronze
            for l, q in zip(f.loops, (luv[i], luv[j], luv[j], luv[i])):
                l[uv].uv = spot if r else q
    f = bm.faces.new(rows[-1])
    f.material_index = dark
    for l in f.loops:
        l[uv].uv = spot
    bm.to_mesh(me)
    bm.free()


def before_save():
    melee_parts()
    show_unit()


def show_unit(u=SHOW):
    import json
    json.dump({k: [o.name for o in unit_objects(k)] for k in UNITS}, open(os.path.join(OUT_DIR, 'bu_zu_units.json'), 'w'), indent=1)
    keep = set(unit_objects(u))
    for o in bpy.data.objects:
        if o.type == 'MESH' and not o.name.startswith('Head_'):
            o.hide_viewport = o.hide_render = o not in keep
    if os.environ.get('NOBAKE') and UNITS[u].get('palette'):            # 只看造型時 (NOBAKE) 直接換上換色版的材質
        swap_materials([o for o in bpy.data.objects if o.type == 'MESH'], core.PALETTES[UNITS[u]['palette']]['remap'])


if __name__ == '__main__':
    WFILES = [('Long_Ji', 'long_ji', None), ('Ge_Long', 'ge_long', None), ('Long_Sword', 'long_sword', None), ('Spear', 'spear', None), ('Crossbow', 'crossbow_light', None),
              ('Shield', 'shield', None), ('Ji_Cross', 'ji_cross', None), ('Ji_Yue', 'ji_yue', None), ('Ji_Duan', 'ji_duan', None), ('Jin_Nu', 'jin_nu', None), ('Mao_Ying', 'mao_ying', None), ('Pi_Chang', 'pi_chang', None),
              ('Crossbow_Back', 'parts/crossbow_back', None), ('Jin_Nu_Back', 'parts/jin_nu_back', None), ('Scabbard_Empty', 'parts/scabbard_empty', None),
              ('Ruishi_Sword', 'ruishi_sword', None), ('Ruishi_Scabbard', 'parts/ruishi_scabbard', None)] + PROJ_FILES
    finish('bu_zu', WEAPONS, WFILES, export_heads=False, shade_extra=shade_bz, cached=tuple('Head_' + t for t in core.FACE_TAGS) + ('Sword', 'Bow'),
           main=False, pre_save=before_save)
    if not os.environ.get('NOBAKE') and not os.environ.get('WEAPONS_ONLY'):      # WEAPONS_ONLY=1: 只重新匯出武器和單獨的零件, 兵種主檔不動
        for u, spec in UNITS.items():
            unit_actions(u)
            core.arm.name = spec['prefix']
            heads = [bpy.data.objects['Head_' + t] for t in core.UNIT_FACES[u]]
            body = [o for o in unit_objects(u, False) if o not in heads]
            if spec.get('palette'):
                use_palette(spec['palette'])
            export_glb(os.path.join(OUT_DIR, u + '.glb'), [core.arm, heads[0]] + body)
            export_glb(os.path.join(OUT_DIR, 'renders', f'_full_{u}.glb'), [core.arm] + heads + [o for o in unit_objects(u) if o not in heads])
            if spec.get('palette'):
                use_palette(spec['palette'], False)
        print('DONE', flush=True)
