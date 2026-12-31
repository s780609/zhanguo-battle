# 主將 (refs/zhu_jiang.jpg)、主將騎兵 (refs/zhu_jiang_qibing.jpg)、秦國銳士高辨識度版 (refs/qin_ruishi_v2.jpg) 的零件
#   —— 由 build_bu_zu.py 以 exec 載入 (接在燕國零件之後, 用自己的亂數)。三個兵種都是黑甲朱繩, 甲片與披膊共用同一組換色貼圖。
#   主將 zhu_jiang:      JiangCrest (冑前的金飾、兩側的翼形飾、冑頂的銅管與紅纓)、JiangTails (兩根長雉尾, 可以不放)、JiangScarf (紅領巾)、
#                        JiangCape (紅披風, 金緣, 上半跟著軀幹、下半跟著 flap_back)、JiangBeast.L/R (披膊上的金獸首)、
#                        JiangBelt (紅腰帶、玉璧帶扣)、JiangJade (劍的玉首玉格)、JiangCuff (左護臂的金箍)、兵器 Mao_Ying (金矛紅纓)
#   主將騎兵 jiang_qibing: WeiqiTassel (冑頂的紅纓)、WeiqiBelt (紅腰帶、皮帶、腰牌), 另用 JiangScarf 和 Mao_Ying
#   秦銳士 qin_ruishi_hei: RuishiHair (束髮髮髻)、RuishiCollar (高立領)、RuishiBelt (纏兩道的皮帶、皮囊)、RuishiWrap.L/R (綁腿外交叉的皮條)、
#                        兵器 Pi_Chang (長鈹), 另用韓國的皮履 JinnuShoe
JR = random.Random(613)
mat('jg_black', (0.022, 0.022, 0.025), 0.95)      # 玄色的袍
mat('jg_red', (0.290, 0.028, 0.026), 0.94)        # 朱紅: 披風、領巾、主將的袍襬
mat('jg_dred', (0.120, 0.020, 0.020), 0.95)       # 暗紅: 騎兵的袖
mat('jg_trim', (0.430, 0.300, 0.095), 0.62)       # 織金的緣
mat('jg1', (0.020, 0.019, 0.021), 0.44)           # 甲片: 黑漆皮
mat('jg2', (0.016, 0.015, 0.017), 0.48)
mat('jg3', (0.026, 0.024, 0.026), 0.42)
mat('jg_lace', (0.300, 0.034, 0.028), 0.80)       # 編甲的朱繩
mat('jg_rim', (0.105, 0.040, 0.028), 0.60)        # 甲緣的赭紅皮邊
mat('jg_helm', (0.026, 0.026, 0.029), 0.40)       # 黑冑
mat('jg_boot', (0.017, 0.016, 0.016), 0.50)       # 黑靴
mat('jg_tassel', (0.330, 0.028, 0.026), 0.72)     # 紅纓
mat('jade', (0.110, 0.360, 0.250), 0.22)          # 玉
mat('rs_wrap', (0.046, 0.044, 0.042), 0.95)       # 秦銳士的黑綁腿
_JG_ARMOR = {'bz1': 'jg1', 'bz2': 'jg2', 'bz3': 'jg3', 'bz_lace': 'jg_lace', 'bz_rim': 'jg_rim', 'helm_d': 'jg_helm', 'boot_l': 'jg_boot', 'trous': 'jg_black'}
JIANG_REMAP = dict(_JG_ARMOR, robe='jg_black', robe_alt='jg_black', robe_sk='jg_red', robe_col='jg_red', robe_hem='jg_trim')
WEIQI_REMAP = dict(_JG_ARMOR, robe='jg_dred', robe_alt='jg_dred', robe_sk='jg_black', robe_col='jg_black', robe_hem='jg_red')
HEI_REMAP = dict(_JG_ARMOR, robe='jg_black', robe_alt='jg_black', robe_sk='jg_black', robe_col='jg_black', robe_hem='jg_black', wrap='rs_wrap')


def tassel(P, base, n, up, back, drop, spread, r=0.0024, mat_name='jg_tassel'):
    """一束纓: 由 base 往上、往後甩再垂下的許多細絲 (方向用頭部座標: +y = 腦後)"""
    for k in range(n):
        a, sp = JR.uniform(0, 2 * pi), JR.uniform(0.15, 1.0) * spread
        dx, dy, L = sp * cos(a), sp * sin(a), JR.uniform(0.72, 1.0)
        ctl = [base, base + HR @ Vector((dx * 0.25, dy * 0.25 + back * 0.10, up * L)), base + HR @ Vector((dx * 0.7, dy * 0.7 + back * 0.55, up * 0.8 * L)),
               base + HR @ Vector((dx, dy + back * L, up * 0.8 * L - drop * L * 0.45)), base + HR @ Vector((dx * 1.1, dy * 1.1 + back * 1.15 * L, up * 0.8 * L - drop * L))]
        path = cr_path(ctl, 3)
        m = len(path) - 1
        tube(P, path, [r * (1 - 0.75 * (i / m) ** 2) for i in range(m + 1)], mat_name, seg=4)


# ============================================================================
# 主將
# ============================================================================
P = part('JiangCrest', 'head', 'Gear')
loft(P, [(0, HY, 1.641, 0.1030, 0.1190), (0, HY, 1.644, 0.1062, 0.1222), (0, HY, 1.682, 0.1056, 0.1212), (0, HY, 1.685, 0.1012, 0.1168)],
     'gold_b', seg=40, caps=(False, False), M=HM)                                                    # 金額帶


def S_brow(u, v):
    """額前的金飾: 下寬上尖"""
    a = radians(-90) + (u - 0.5) * radians(70) * (1 - 0.88 * max(v, 0.0) ** 0.8)
    z = 1.650 + 0.086 * v
    return cap_pt(a, min(z, 1.749), 0.0042 + 0.002 * sin(pi * u))


sheet(P, S_brow, 14, 10, 'gold_b', thick=0.003)
tube(P, [S_brow(0.5, k / 8) + cap_nrm(S_brow(0.5, k / 8)) * 0.003 for k in range(9)], [0.0050 - 0.0030 * k / 8 for k in range(9)], 'gold_b', seg=6)    # 中脊
q = S_brow(0.5, 0.22)
stud(P, q + cap_nrm(q) * 0.004, cap_nrm(q), Vector((0, 0, 1)), 0.0085, 'jade', seg=10)
for s in (1, -1):                                                                                    # 兩側的翼形飾: 三片往後上方張開的金葉
    b0 = cap_pt(radians(-14 if s > 0 else 194), 1.662, 0.005)
    for k, (dv, ln, wd) in enumerate((((0.34, 0.10, 0.94), 0.100, 0.034), ((0.46, 0.46, 0.76), 0.108, 0.031), ((0.52, 0.80, 0.42), 0.092, 0.027))):
        d = HR @ Vector((s * dv[0], dv[1], dv[2])).normalized()
        nrm = HR @ Vector((s, -0.20, -0.25)).normalized()
        pts = [b0 + HR @ Vector((0, 0.012 * k, -0.004 * k)) + d * (ln * t) + nrm * (0.016 * sin(pi * t * 0.9)) for t in (0, 0.25, 0.5, 0.75, 0.92, 1.0)]
        tube(P, pts, [(0.0022, wd * w) for w in (0.50, 0.95, 1.00, 0.72, 0.36, 0.06)], 'gold_b', seg=6, normals=[nrm] * 6)
        tube(P, [q + nrm * 0.002 for q in pts[:-1]], 0.0026, 'gold_b', seg=5)
    stud(P, b0 + HR @ Vector((s * 0.004, 0.012, 0.006)), HR @ Vector((s, 0, 0)), Vector((0, 0, 1)), 0.0100, 'gold_b', seg=10)
loft(P, [(0, HY, 1.781, 0.0090, 0.0090), (0, HY + 0.002, 1.792, 0.0100, 0.0100), (0, HY + 0.006, 1.814, 0.0112, 0.0112),
         (0, HY + 0.007, 1.819, 0.0124, 0.0124), (0, HY + 0.008, 1.823, 0.0104, 0.0104)], 'gold_b', seg=10, M=HM)     # 插羽的銅管
JC0 = HM @ Vector((0, HY + 0.007, 1.818))
tassel(P, JC0, 70, 0.055, 0.120, 0.270, 0.055, r=0.0028)                                             # 紅纓: 往腦後甩下去

P = part('JiangTails', 'head', 'Gear')
for sg in (1, -1):
    b0 = JC0 + HR @ Vector((sg * 0.005, 0, 0))
    ctl = [b0, b0 + HR @ Vector((sg * 0.008, 0, 0.030))] + [b0 + HR @ Vector((sg * x, y, z)) for x, y, z in (
        (0.030, 0.004, 0.130), (0.068, 0.010, 0.265), (0.120, 0.020, 0.380), (0.190, 0.034, 0.455), (0.270, 0.050, 0.470),
        (0.345, 0.066, 0.420), (0.400, 0.082, 0.320), (0.435, 0.096, 0.200), (0.455, 0.108, 0.075))]
    tail_feather(P, cr_path(ctl, 10), (0.25 * sg, -0.95, 0.12), 0.0270 + 0.001 * sg)

# --- 紅領巾: 繞頸一圈, 喉前打結, 垂下一片三角巾 (主將和主將騎兵共用) ---
P = part('JiangScarf', 'chest')
_a = [2 * pi * k / 32 for k in range(33)]
tube(P, [torso_ang(a, 1.458 + 0.010 * sin(a), 0.002) for a in _a[:-1]], [(0.0150 + 0.002 * sin(5 * a), 0.0240 + 0.003 * sin(3 * a + 1)) for a in _a[:-1]],
     'jg_red', seg=10, closed=True, up=(0, 0, 1))


def S_bib(u, v):
    a = radians(-90) + (u - 0.5) * radians(88) * max(1 - v, 0.0) ** 0.8
    z = 1.452 - 0.112 * v
    return torso_ang(a, z, 0.014 + 0.014 * sin(pi * min(1.0, v * 1.2) * 0.5) + 0.003 * sin(u * 9 + v * 5))


sheet(P, S_bib, 16, 12, 'jg_red', thick=-0.0035)
KN = torso_ang(radians(-90), 1.440, 0.030)
sphere(P, KN, 0.0170, 'jg_red', seg=12, rings=8, scale=(1.25, 0.8, 0.9))
for sx, ln in ((1, 0.085), (-1, 0.100)):                                                             # 結下的兩條巾尾
    tube(P, [KN + Vector((sx * 0.006, -0.004, -0.006)), KN + Vector((sx * 0.026, -0.012, -ln * 0.5)), KN + Vector((sx * 0.040, -0.006, -ln))],
         [(0.0040, 0.0120), (0.0034, 0.0170), (0.0012, 0.0200)], 'jg_red', seg=6, normals=[Vector((0, -1, 0.1)).normalized()] * 3)


# --- 紅披風 ---
def cape_w(co):
    t = sstep(1.00, 0.72, co.z)
    w = {k: v * (1 - t) for k, v in torso_w(co).items()}
    w['flap_back'] = t
    return w


P = part('JiangCape', wfn=cape_w)
CZ0, CZ1 = 1.440, 0.360


def S_cape(u, v):
    a0 = radians(25 - 19 * max(v, 0.0) ** 0.7)
    a = a0 + (pi - 2 * a0) * u
    z = CZ0 + (CZ1 - CZ0) * v
    if z > 1.02:
        q = torso_ang(a, z, 0.036 + 0.030 * v)
        k = 1 + 0.020 * v * folds(a, z, 7, 1.3)
        return Vector((q.x * k, q.y * k, q.z))
    t = (1.02 - z) / (1.02 - CZ1)
    k = 1 + (0.035 + 0.105 * v) * folds(a, z, 7, 1.3)
    rx, ry = 0.2185 + 0.120 * t, 0.1770 + 0.100 * t
    x, y = se(a, rx * k, ry * k, NT)
    return Vector((x, 0.004 + 0.024 * t + y, z - 0.016 * v * (0.5 + 0.5 * sin(a * 6 + 1.0))))


sheet(P, S_cape, 64, 56, 'jg_red', thick=-0.0045, band=(0.945, 1.0, 'jg_trim'))
for uu in (0.0, 1.0):                                                                                # 兩側的金緣
    pts = [S_cape(uu, 0.04 + 0.96 * k / 40) for k in range(41)]
    bound_strap(P, pts, [Vector((q.x, q.y, 0)).normalized() for q in pts], 0.042, 0.006, 'jg_trim')
for s in (1, -1):                                                                                    # 由披風上角繞過肩頭到胸前的兩條, 各用一枚金扣別住
    def S_sh(u, v, s=s):
        a = radians(25) + (radians(-58) - radians(25)) * v
        a = a if s > 0 else pi - a
        return torso_ang(a, 1.442 - 0.030 * v - 0.050 * u * (1 - 0.55 * v), 0.034 - 0.010 * v)
    sheet(P, S_sh, 4, 14, 'jg_red', thick=-0.004)
    q = S_sh(0.5, 0.97)
    n = Vector((q.x, q.y, 0)).normalized()
    MB = frame(q + n * 0.004, n)
    loft(P, [(0, 0, 0, 0.0225, 0.0225), (0, 0, 0.005, 0.0210, 0.0210), (0, 0, 0.0085, 0.0135, 0.0135), (0, 0, 0.0100, 0.0030, 0.0030)], 'gold_b', seg=16, M=MB)

# --- 披膊上的金獸首 ---
for s in (1, -1):
    sfx = '.L' if s > 0 else '.R'
    P = part('JiangBeast' + sfx, 'pauldron' + sfx, 'Gear')
    MBh = frame(Vector((s * (SH + 0.040), -0.012, AZ + 0.074)), Vector((s * 0.30, -0.30, 1.0)), Vector((s, 0, -0.25)))    # local z = 獸面朝外, local x = 往口鼻 (沿手臂往外)
    if s < 0:
        MBh = MBh @ Matrix.Scale(-1, 4, (0, 1, 0))
    def bs(c, r, sc=(1, 1, 1), m='gold_b', seg=14):
        loft(P, [(c[0], c[1], c[2] - r * sc[2] * cos(pi * k / 6), r * sc[0] * sin(pi * k / 6) + 0.0004, r * sc[1] * sin(pi * k / 6) + 0.0004) for k in range(7)],
             m, seg=seg, M=MBh)
    bs((0.000, 0, 0.004), 0.052, (1.12, 1.00, 0.52))                                                 # 顱
    bs((0.044, 0, 0.012), 0.030, (1.00, 1.05, 0.62))                                                 # 吻
    bs((0.066, 0, 0.022), 0.0115, (0.9, 1.3, 0.8))                                                   # 鼻
    for sy in (1, -1):
        bs((0.010, sy * 0.022, 0.026), 0.0080, (1, 1, 1), 'jade', 8)                                 # 眼
        tube(P, [MBh @ Vector((x, sy * y, z)) for x, y, z in ((0.020, 0.006, 0.031), (0.006, 0.020, 0.036), (-0.006, 0.036, 0.030), (-0.010, 0.048, 0.018))],
             [0.0060, 0.0075, 0.0065, 0.0035], 'gold_b', seg=6)                                      # 眉
        tube(P, [MBh @ Vector((x, sy * y, z)) for x, y, z in ((-0.030, 0.030, 0.016), (-0.046, 0.044, 0.030), (-0.058, 0.050, 0.050))],
             [(0.0050, 0.0130), (0.0040, 0.0110), (0.0010, 0.0020)], 'gold_b', seg=6, normals=[MBh.to_3x3() @ Vector((0.6, 0, 0.8))] * 3)    # 耳
        tube(P, [MBh @ Vector((0.066, sy * 0.014, 0.004)), MBh @ Vector((0.084, sy * 0.015, -0.004)), MBh @ Vector((0.098, sy * 0.013, -0.016))],
             [0.0055, 0.0040, 0.0008], 'gold_b', seg=6)                                              # 獠牙
        tube(P, [MBh @ Vector((0.052, sy * 0.030, 0.006)), MBh @ Vector((0.064, sy * 0.022, 0.002)), MBh @ Vector((0.070, sy * 0.008, 0.002))],
             0.0045, 'gold_b', seg=6)                                                                # 唇
    for k in range(9):                                                                               # 腦後一圈鬃毛的捲
        a = radians(110 + 140 * k / 8)
        c = (0.056 * cos(a) * 1.10, 0.056 * sin(a), 0.004)
        tube(P, [MBh @ Vector((c[0] + 0.011 * cos(t) * cos(a), c[1] + 0.011 * cos(t) * sin(a), c[2] + 0.011 * sin(t))) for t in [pi * j / 5 for j in range(6)]],
             [0.0062, 0.0068, 0.0064, 0.0056, 0.0044, 0.0020], 'gold_b', seg=6)

# --- 紅腰帶與玉璧帶扣 ---
P = part('JiangBelt', 'hips')
band(P, (0, 0), 0.978, 1.066, 0.1930, 0.1510, 'jg_red', seg=48, n=NT)
band(P, (0, 0), 1.000, 1.044, 0.1954, 0.1534, 'belt', seg=48, n=NT)
for z in (1.004, 1.040):
    loop = [Vector((*se_arc(k / 96, 0.1956, 0.1536, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
for k in range(1, 12):                                                                               # 帶上的小銅泡
    q = Vector((*se_arc(k / 12 - 0.25, 0.1960, 0.1540, NT), 1.022))
    stud(P, q, Vector((q.x, q.y, 0)).normalized(), Vector((0, 0, 1)), 0.0062, 'gold_b', seg=8)
MJ = frame(Vector((0, -0.1580, 1.022)), Vector((0, -1, 0)))
loft(P, [(0, 0, 0, 0.0330, 0.0330), (0, 0, 0.006, 0.0330, 0.0330), (0, 0, 0.008, 0.0290, 0.0290)], 'gold_b', seg=24, M=MJ)
loft(P, [(0, 0, 0.006, 0.0270, 0.0270), (0, 0, 0.011, 0.0255, 0.0255), (0, 0, 0.013, 0.0150, 0.0150), (0, 0, 0.0135, 0.0090, 0.0090)], 'jade', seg=24, M=MJ,
     caps=(False, False))
loft(P, [(0, 0, 0.010, 0.0095, 0.0095), (0, 0, 0.014, 0.0085, 0.0085), (0, 0, 0.016, 0.0030, 0.0030)], 'gold_b', seg=12, M=MJ)
for sx in (-1, 1):                                                                                   # 帶下垂著兩條紅綬
    tube(P, [Vector((sx * 0.050, -0.160, 0.985)), Vector((sx * 0.060, -0.172, 0.900)), Vector((sx * 0.066, -0.178, 0.800))],
         [(0.0030, 0.0150), (0.0030, 0.0160), (0.0020, 0.0180)], 'jg_red', seg=6, normals=[Vector((0, -1, 0))] * 3)
    box(P, (sx * 0.066, -0.180, 0.792), (0.038, 0.006, 0.016), 'gold_b')

# --- 劍的玉首與玉格 ---
P = part('JiangJade', 'scabbard', 'Gear')
_SG, _ST = BONES['scabbard'][0], BONES['scabbard'][1]
MSJ = frame(_SG, _ST - _SG, (1, 0, 0))
loft(P, [(0, 0, -0.023, 0.0130, 0.0330), (0, 0, -0.011, 0.0150, 0.0420), (0, 0, 0.001, 0.0135, 0.0330)], 'jade', seg=12, M=MSJ, n=1.4, smooth=False)
loft(P, [(0, 0, -0.147, 0.0140, 0.0160), (0, 0, -0.155, 0.0260, 0.0280), (0, 0, -0.168, 0.0250, 0.0270), (0, 0, -0.173, 0.0150, 0.0170)], 'jade', seg=20, M=MSJ)
for z in (0.30, 0.46):                                                                               # 鞘上的金箍
    loft(P, [(0, 0, z, 0.0122, 0.0250 - 0.006 * z), (0, 0, z + 0.022, 0.0122, 0.0248 - 0.006 * z)], 'gold_b', M=MSJ, seg=16, n=2.6, smooth=False, caps=(False, False))

# --- 左護臂的金箍 ---
P = part('JiangCuff', 'forearm.L', 'Gear')
_a = [2 * pi * k / 20 for k in range(20)]
for x_ in (0.585, 0.650, 0.716):
    r_ = 0.0545 - (x_ - 0.576) / 0.150 * 0.0145 + 0.0022
    tube(P, [Vector((x_, r_ * sin(t), AZ - r_ * cos(t))) for t in _a], [(0.0026, 0.0075)] * 20, 'gold_b', seg=6, closed=True, up=(1, 0, 0))

# --- 金矛紅纓 ---
P = part('Mao_Ying', 'prop.R', 'Weapons')
MTOP = 2.00 - POLE_BUTT
pole(P, MR, POLE_BUTT, MTOP, bands=(MTOP - 0.50,))
loft(P, [(0, 0, MTOP - 0.150, SR + 0.0005, SR + 0.0005), (0, 0, MTOP - 0.145, SR + 0.0040, SR + 0.0040), (0, 0, MTOP - 0.120, SR + 0.0034, SR + 0.0034),
         (0, 0, MTOP - 0.112, SR + 0.0060, SR + 0.0060), (0, 0, MTOP - 0.100, SR + 0.0030, SR + 0.0030), (0, 0, MTOP - 0.020, SR + 0.0026, SR + 0.0026),
         (0, 0, MTOP - 0.010, SR + 0.0058, SR + 0.0058), (0, 0, MTOP + 0.004, SR + 0.0030, SR + 0.0030), (0, 0, MTOP + 0.070, 0.0100, 0.0100)],
     'gold_b', seg=16, M=MR)                                                                         # 骹: 兩道凸箍
for sy in (1, -1):                                                                                   # 矛葉根部往兩側翹出的小翼
    tube(P, [(0, sy * 0.008, MTOP + 0.040), (0, sy * 0.026, MTOP + 0.050), (0, sy * 0.036, MTOP + 0.074)], [(0.0045, 0.0090), (0.0035, 0.0075), (0.0008, 0.0015)],
         'gold_b', seg=6, up=(1, 0, 0), M=MR)
loft(P, [(0, 0, MTOP + 0.055, 0.0058, 0.0105), (0, 0, MTOP + 0.130, 0.0066, 0.0290), (0, 0, MTOP + 0.270, 0.0048, 0.0205),
         (0, 0, MTOP + 0.410, 0.0012, 0.0025)], 'gold_b', seg=8, M=MR, n=1.0, smooth=False)          # 矛葉
for k in range(46):                                                                                  # 紅纓: 繫在骹下, 繞著柄垂下
    a, L = 2 * pi * k / 46 + JR.uniform(-0.1, 0.1), JR.uniform(0.150, 0.235)
    r0 = SR + 0.0040
    tube(P, [(r0 * cos(a), r0 * sin(a), MTOP - 0.152), (2.4 * r0 * cos(a), 2.4 * r0 * sin(a), MTOP - 0.152 - L * 0.30),
             (2.9 * r0 * cos(a + 0.2), 2.9 * r0 * sin(a + 0.2), MTOP - 0.152 - L * 0.65), (2.2 * r0 * cos(a + 0.3), 2.2 * r0 * sin(a + 0.3), MTOP - 0.152 - L)],
         [0.0030, 0.0032, 0.0028, 0.0008], 'jg_tassel', seg=4, M=MR)
band(P, (0, 0), MTOP - 0.160, MTOP - 0.148, SR + 0.0052, SR + 0.0052, 'gold_b', M=MR, seg=16)

# ============================================================================
# 主將騎兵
# ============================================================================
P = part('WeiqiTassel', 'head', 'Gear')
tassel(P, HM @ Vector((0, HY, 1.787)), 60, 0.070, 0.085, 0.190, 0.050, r=0.0027)
band(P, (0, HY), 1.784, 1.792, 0.0100, 0.0100, 'bronze', M=HM, seg=12)

P = part('WeiqiBelt', 'hips')
band(P, (0, 0), 0.982, 1.064, 0.1928, 0.1508, 'jg_red', seg=48, n=NT)
band(P, (0, 0), 1.002, 1.042, 0.1952, 0.1532, 'belt', seg=48, n=NT)
for z in (1.006, 1.038):
    loop = [Vector((*se_arc(k / 96, 0.1954, 0.1534, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
box(P, (0, -0.1578, 1.022), (0.050, 0.010, 0.046), 'bronze')
box(P, (0, -0.1638, 1.022), (0.028, 0.006, 0.026), 'belt')
TG = Vector((-0.085, -0.166, 0.990))                                                                 # 右前的腰牌
tube(P, [TG + Vector((0, 0.006, 0.012)), TG + Vector((0, -0.002, -0.020))], 0.0026, 'leather_dark', seg=5)
box(P, TG + Vector((0, -0.004, -0.062)), (0.036, 0.006, 0.078), 'bronze')
box(P, TG + Vector((0, -0.0075, -0.062)), (0.024, 0.002, 0.060), 'gold_b')

# ============================================================================
# 秦國銳士 (高辨識度版)
# ============================================================================
P = part('RuishiHair', 'head', 'Gear')
hair_fitted(P, band=None, tails=False, pin=True)

P = part('RuishiCollar', 'chest')
RC0, RC1 = radians(-66), radians(246)


def S_rc(u, v, off=0.0):
    a = RC0 + (RC1 - RC0) * u
    z = 1.572 - 0.135 * v - 0.040 * max(0.0, -sin(a)) ** 2
    r = 0.074 + 0.032 * max(v, 0.0) ** 1.3 + off
    return Vector((r * cos(a), 0.014 + (r + 0.006) * sin(a), z))


sheet(P, S_rc, 34, 8, 'jg_black', thick=0.0065)
_rim = [S_rc(0, 1 - k / 6) for k in range(6)] + [S_rc(k / 34, 0.0) for k in range(35)] + [S_rc(1, k / 6) for k in range(1, 7)]
tube(P, [q + Vector((q.x, q.y - 0.014, 0)).normalized() * 0.0030 for q in _rim], 0.0042, 'jg_rim', seg=6)

P = part('RuishiBelt', 'hips')
for z0, z1, tilt in ((0.992, 1.024, 0.010), (1.030, 1.060, -0.010)):                                 # 皮帶纏兩道, 一高一低
    loop = [Vector((*se_arc(k / 64, 0.1946, 0.1526, NT), 0)) for k in range(64)]
    tube(P, [Vector((q.x, q.y, (z0 + z1) / 2 + tilt * q.x / 0.19)) for q in loop], [(0.0032, (z1 - z0) / 2)] * 64, 'belt', seg=8, closed=True, up=(0, 0, 1))
box(P, (0.030, -0.1575, 1.012), (0.044, 0.010, 0.040), 'bronze')
box(P, (0.030, -0.1632, 1.012), (0.024, 0.006, 0.022), 'belt')
tube(P, [Vector((0.060, -0.158, 1.004)), Vector((0.082, -0.166, 0.960)), Vector((0.088, -0.168, 0.905))], [(0.0026, 0.0130)] * 3, 'belt', seg=6,
     normals=[Vector((0, -1, 0))] * 3)                                                               # 垂下的帶尾
_pa = radians(-142)                                                                                  # 右側的皮囊
_pc = Vector((*se(_pa, 0.2075, 0.1660, NT), 0.935))
_pn = Vector((cos(_pa), sin(_pa) * 0.2075 / 0.1660, 0)).normalized()
MRP = Matrix((Vector((0, 0, 1)).cross(_pn), _pn, Vector((0, 0, 1)))).transposed().to_4x4()
MRP.translation = _pc
loft(P, [(0, 0.012, -0.046, 0.026, 0.008), (0, 0.016, -0.038, 0.034, 0.016), (0, 0.020, 0.000, 0.038, 0.020), (0, 0.019, 0.034, 0.037, 0.018),
         (0, 0.014, 0.044, 0.031, 0.011)], 'leather', seg=20, n=3.2, M=MRP)
loft(P, [(0, 0.020, 0.047, 0.0335, 0.0130), (0, 0.0225, 0.036, 0.0395, 0.0200), (0, 0.0235, 0.006, 0.0405, 0.0215),
         (0, 0.0245, -0.012, 0.0320, 0.0210), (0, 0.0250, -0.022, 0.0170, 0.0205)], 'leather_dark', seg=20, n=3.2, M=MRP,
     caps=(True, False), a0=radians(18), a1=radians(162))
stud(P, MRP @ Vector((0, 0.046, -0.014)), MRP.to_3x3() @ Vector((0, 1, 0)), Vector((0, 0, 1)), 0.0048, 'bronze')
for sx in (-0.020, 0.020):
    tube(P, [MRP @ Vector((sx, 0.004, 0.036)), MRP @ Vector((sx, -0.002, 0.060)), MRP @ Vector((sx, -0.006, 0.086))],
         [(0.0020, 0.0075)] * 3, 'leather_dark', seg=6, normals=[MRP.to_3x3() @ Vector((0, 1, 0))] * 3)

for s in (1, -1):                                                                                    # 綁腿外交叉的寬皮條
    sfx = '.L' if s > 0 else '.R'
    P = part('RuishiWrap' + sfx, wfn=leg_w(sfx))
    for hand in (1, -1):
        pts, nr = [], []
        for k in range(41):
            t = k / 40
            z = 0.405 + (0.150 - 0.405) * t
            r, cy = lerp_tab(CALF, z)
            th = -pi / 2 + hand * 2 * pi * 1.25 * t
            r = r * 1.075 + 0.0045
            pts.append(Vector((s * (HIPX + r * cos(th)), cy + r * 1.03 * sin(th), z)))
            nr.append(Vector((s * cos(th), sin(th), 0)))
        tube(P, pts, [(0.0022, 0.0090)] * 41, 'belt', seg=6, normals=nr)
    for z in (0.412, 0.146):
        r, cy = lerp_tab(CALF, z)
        r = r * 1.075 + 0.0050
        tube(P, [Vector((s * (HIPX + r * cos(a)), cy + r * 1.03 * sin(a), z)) for a in [2 * pi * k / 20 for k in range(20)]], [(0.0024, 0.0100)] * 20,
             'belt', seg=6, closed=True, up=(0, 0, 1))

# --- 長鈹: 長柄上裝一把劍身 ---
P = part('Pi_Chang', 'prop.R', 'Weapons')
PTOP = 1.93 - POLE_BUTT
pole(P, MR, POLE_BUTT, PTOP, bands=())
loft(P, [(0, 0, PTOP - 0.110, SR + 0.0005, SR + 0.0005), (0, 0, PTOP - 0.105, SR + 0.0034, SR + 0.0034), (0, 0, PTOP + 0.006, SR + 0.0028, SR + 0.0028),
         (0, 0, PTOP + 0.016, 0.0090, 0.0150)], 'bronze', seg=16, M=MR)                              # 銅箍
loft(P, [(0, 0, PTOP + 0.014, 0.0080, 0.0400), (0, 0, PTOP + 0.022, 0.0095, 0.0440), (0, 0, PTOP + 0.032, 0.0075, 0.0300)], 'bronze', seg=12, M=MR, n=1.4,
     smooth=False)                                                                                   # 格
loft(P, [(0, 0, PTOP + 0.030, 0.0046, 0.0200), (0, 0, PTOP + 0.330, 0.0040, 0.0170), (0, 0, PTOP + 0.440, 0.0028, 0.0110), (0, 0, PTOP + 0.490, 0.0008, 0.0016)],
     'gold_b', seg=8, M=MR, n=1.0, smooth=False)                                                     # 鈹身 (菱形截面)
for k in range(5):
    wrap_cord(P, MR, PTOP - 0.150 - 0.030 * k)
for a_, ln in ((0.6, 0.110), (2.4, 0.085)):                                                          # 纏繩的兩條繩尾
    tube(P, [(SR * cos(a_), SR * sin(a_), PTOP - 0.270), (1.8 * SR * cos(a_), 1.8 * SR * sin(a_), PTOP - 0.270 - ln * 0.5), (1.6 * SR * cos(a_), 1.6 * SR * sin(a_), PTOP - 0.270 - ln)],
         0.0024, 'leather_dark', seg=5, M=MR)


def shade_jiang():
    for n in ('jg_black', 'jg_red', 'jg_dred'):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.70, ao=0.65, weave=260)
    shade('jg_trim', var=0.22, nscale=30, bump=0.9, bscale=1200, rvar=0.06, dirt=0.25, ao=0.6, weave=300)
    shade('rs_wrap', var=0.16, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.25, mud=0.50, ao=0.70, weave=300)
    for n in ('jg1', 'jg2', 'jg3'):
        shade(n, var=0.30, nscale=70, bump=0.35, bscale=380, rvar=0.18, bevel=0.0012, island=0.14, dirt=0.40, ao=0.80, edge=((0.13, 0.07, 0.05), 0.4), coat=0.25)
    shade('jg_lace', var=0.22, nscale=60, bump=0.6, bscale=900, rvar=0.05, dirt=0.35, ao=0.5)
    shade('jg_rim', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.7, edge=((0.26, 0.12, 0.08), 0.5))
    shade('jg_helm', var=0.26, nscale=40, bump=0.30, bscale=420, rvar=0.20, bevel=0.0012, dirt=0.30, ao=0.7, edge=((0.14, 0.13, 0.13), 0.5))
    shade('jg_boot', var=0.22, nscale=30, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, dirt=0.12, mud=0.15, ao=0.7, edge=((0.07, 0.06, 0.06), 0.3))
    shade('jg_tassel', var=0.25, nscale=120, bump=0.8, bscale=1500, rvar=0.05, ao=0.55)
    shade('jade', var=0.22, nscale=9, bump=0.06, bscale=300, rvar=0.10, ao=0.4)
