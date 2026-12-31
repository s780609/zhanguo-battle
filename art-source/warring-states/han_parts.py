# 韓國勁弩 (refs/han_jinnu.jpg) 的零件 —— 由 build_bu_zu.py 以 exec 載入 (接在齊國藍袍版之後, 用自己的亂數)
#   身體、甲、披膊、護臂、斜背帶、行縢都沿用灰綠袍系列; 換色版 (core.PALETTES['han']): 藍灰的袍、赭紅的領與下襬、
#   深灰的褲、灰色的行縢、褐色皮甲片配深色編繩。不戴冑、不穿草鞋。
#   JinnuCap        平頂皮弁: 四片縫合的帽身、釘銅泡的帽箍、兩側護耳、腦後的護頸、頷下的繫繩
#   JinnuGuard      左胸的皮護 (拉弦時護住胸口), 半硬, 跟著身甲動
#   JinnuSash       赭紅腰帶外加一條皮帶, 右前掛著拉弦用的銅腰鉤
#   JinnuQuiver     右後腰的盒形箭箙: 木胎皮面、銅包角, 裡面插著弩矢
#   JinnuShoe.L/R   皮履 (取代草鞋)
#   Jin_Nu          強弩: 比輕弩大 1.28 倍, 弩臂加銅飾與纏繩, 前端有腳蹬, 掛在 prop.R
HNR = random.Random(307)
mat('han_robe', (0.118, 0.148, 0.185), 0.95)      # 藍灰麻袍
mat('han_trim', (0.175, 0.048, 0.038), 0.95)      # 赭紅: 領、下襬的緣、腰帶
mat('han_trous', (0.044, 0.044, 0.042), 0.94)     # 深灰的褲
mat('han_wrap', (0.215, 0.205, 0.185), 0.95)      # 灰色的行縢
mat('han1', (0.088, 0.046, 0.027), 0.52)          # 甲片: 褐色熟皮
mat('han2', (0.072, 0.039, 0.023), 0.56)
mat('han3', (0.104, 0.054, 0.031), 0.50)
mat('han_lace', (0.032, 0.021, 0.016), 0.85)      # 編甲的深色皮繩
mat('han_rim', (0.130, 0.075, 0.042), 0.60)       # 甲緣的皮邊
mat('han_cap', (0.082, 0.047, 0.030), 0.60)       # 皮弁
HAN_REMAP = {'robe': 'han_robe', 'robe_sk': 'han_robe', 'robe_alt': 'han_robe', 'robe_col': 'han_trim', 'robe_hem': 'han_trim', 'trous': 'han_trous', 'wrap': 'han_wrap',
             'bz1': 'han1', 'bz2': 'han2', 'bz3': 'han3', 'bz_lace': 'han_lace'}

# --- 平頂皮弁 ---
P = part('JinnuCap', 'head', 'Gear')
HCAP = [(1.648, 0.1030, 0.1190), (1.690, 0.1048, 0.1210), (1.730, 0.1066, 0.1230), (1.754, 0.1078, 0.1244), (1.760, 0.1040, 0.1200),
        (1.763, 0.0700, 0.0810), (1.764, 0.0350, 0.0400), (1.7645, 0.0040, 0.0045)]                    # 帽身往上略張, 平頂
loft(P, [(0, HY, z, rx, ry) for z, rx, ry in HCAP], 'han_cap', seg=40, caps=(False, True), M=HM)


def hcap_pt(a, z, off=0.0):
    rx, ry = lerp_tab(HCAP, z)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a), z))


for a_deg in (-90, 0, 90, 180):                                                                      # 四道縫線, 在帽頂會合
    pts = [hcap_pt(radians(a_deg), z, 0.0016) for z in (1.7642, 1.7635, 1.761, 1.754, 1.730, 1.705, 1.680)]
    nr = [Vector((0, 0, 1))] * 2 + [cap_nrm(q) for q in pts[2:]]
    ribbon(P, pts, nr, 0.011, 0.0030, 'leather_dark')
    for sd in (-1, 1):
        stitch_line(P, pts[2:], nr[2:], lift=0.0002, side=sd * 0.0080)
tube(P, [hcap_pt(2 * pi * k / 40, 1.755, 0.0012) for k in range(40)], 0.0034, 'leather_dark', seg=6, closed=True)    # 帽頂的折邊
loft(P, [(0, HY, 1.646, 0.1040, 0.1200), (0, HY, 1.648, 0.1066, 0.1228), (0, HY, 1.680, 0.1072, 0.1234), (0, HY, 1.682, 0.1046, 0.1208)],
     'leather_dark', seg=40, caps=(False, False), M=HM)                                              # 帽箍
for k in range(16):
    a = 2 * pi * (k + 0.5) / 16
    q = HM @ Vector((0.1072 * cos(a), HY + 0.1234 * sin(a), 1.664))
    stud(P, q, cap_nrm(q), Vector((0, 0, 1)), 0.0044, 'stud')


def S_hnape(u, v, off=0.0):
    """腦後的護頸: 由兩鬢繞到腦後, 垂到頸根"""
    a = AV0 + (AV1 - AV0) * u
    z = 1.650 - 0.118 * v
    k = 0.003 + 0.016 * max(v, 0.0) ** 1.2 + off
    return HM @ Vector(((0.1018 + k) * cos(a), HY + 0.004 * v + (0.1178 + k) * sin(a), z))


sheet(P, S_hnape, 44, 8, 'han_cap', thick=0.004)
_rim = [S_hnape(k / 44, 1.0, 0.0030) for k in range(45)]
bound_strap(P, _rim, [(q - HM @ Vector((0, HY, 1.56))).normalized() for q in _rim], 0.012, 0.004, 'leather_dark')
for s in (1, -1):                                                                                    # 護耳
    S = S_earflap(s)
    sheet(P, S, 10, 14, 'han_cap', thick=0.004 * s)
    rim = [S(0, k / 14) for k in range(2, 15)] + [S(k / 6, 1.0) for k in range(1, 6)] + [S(1, 1 - k / 14) for k in range(0, 13)]
    out = [(q - HM @ Vector((0, HY, (HM.inverted() @ q).z))).normalized() for q in rim]
    tube(P, [q + n * 0.0012 for q, n in zip(rim, out)], 0.0040, 'leather_dark', seg=6)
    q = S(0.5, 0.30)
    n = HR @ Vector((s * cos(radians(-24)), sin(radians(-24)), 0))
    stud(P, q + n * 0.0045, n, Vector((0, 0, 1)), 0.0042, 'stud')
    tip = S(0.5, 0.97)                                                                               # 頷下的繫繩
    tube(P, [tip, HL(s * 0.058, -0.045, -0.109), HL(s * 0.032, -0.059, -0.123), HL(s * 0.005, -0.066, -0.129)], 0.0024, 'wcord', seg=6)

# --- 左胸的皮護 ---
P = part('JinnuGuard', 'chest')
P.soft = torso_w
GA0, GA1, GZ0, GZ1 = radians(-84), radians(-24), 1.236, 1.350


def S_guard(u, v):
    a = GA0 + (GA1 - GA0) * u
    z = GZ1 + (GZ0 - GZ1) * v
    k = 1 - 0.55 * max(0.0, v - 0.55) / 0.45 * abs(2 * u - 1) ** 2.2            # 下緣兩角收圓
    a = (GA0 + GA1) / 2 + (a - (GA0 + GA1) / 2) * (0.90 + 0.10 * k)
    return torso_ang(a, z + (1 - k) * 0.020, 0.0185)


sheet(P, S_guard, 16, 12, 'leather', thick=-0.0045)
_rim = [S_guard(0, k / 12) for k in range(13)] + [S_guard(k / 16, 1.0) for k in range(1, 17)] + [S_guard(1, 1 - k / 12) for k in range(1, 13)] \
    + [S_guard(1 - k / 16, 0.0) for k in range(1, 17)]
_c = S_guard(0.5, 0.5)
_n = torso_nrm((GA0 + GA1) / 2, (GZ0 + GZ1) / 2)
stitch_line(P, [q + (_c - q).normalized() * 0.007 for q in _rim], [_n] * len(_rim), lift=0.0004)
for u_, v_ in ((0.12, 0.12), (0.88, 0.12), (0.18, 0.80), (0.82, 0.80)):
    stud(P, S_guard(u_, v_), _n, Vector((0, 0, 1)), 0.0048, 'stud')
tube(P, [S_guard(0.20, 0.0) + _n * 0.001, torso_ang(radians(-70), 1.385, 0.0175), torso_ang(radians(-66), 1.415, 0.0150)], [(0.0022, 0.0105)] * 3,
     'leather_dark', seg=6, up=(0, 1, 0))                                                            # 往上繫到肩帶的皮條

# --- 腰帶與腰鉤 ---
P = part('JinnuSash', 'hips')
band(P, (0, 0), 0.984, 1.062, 0.1926, 0.1506, 'han_trim', seg=48, n=NT)
band(P, (0, 0), 1.004, 1.042, 0.1950, 0.1530, 'belt', seg=48, n=NT)
for z in (1.008, 1.038):
    loop = [Vector((*se_arc(k / 96, 0.1952, 0.1532, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
box(P, (0, -0.1575, 1.023), (0.046, 0.010, 0.044), 'bronze')                                         # 帶扣
box(P, (0, -0.1635, 1.023), (0.026, 0.006, 0.024), 'belt')
HK = Vector((-0.112, -0.146, 1.006))                                                                 # 腰鉤: 掛在右前, 上弦時鉤住弓弦往上拉
tube(P, [HK + Vector((0.010 * cos(a), -0.004, 0.004 + 0.010 * sin(a))) for a in [2 * pi * k / 14 for k in range(14)]], 0.0028, 'bronze', seg=6, closed=True)
tube(P, [HK + Vector(q) for q in ((0, -0.005, -0.006), (0, -0.007, -0.040), (0, -0.008, -0.085), (0.002, -0.014, -0.112), (0.004, -0.030, -0.128),
                                  (0.004, -0.050, -0.124), (0.003, -0.062, -0.106), (0.002, -0.066, -0.084))],
     [0.0052, 0.0060, 0.0064, 0.0064, 0.0060, 0.0052, 0.0042, 0.0028], 'bronze', seg=8)
sphere(P, HK + Vector((0, -0.007, -0.040)), 0.0085, 'bronze', seg=10, rings=6, scale=(1.0, 0.8, 1.3))

# --- 盒形箭箙 ---
P = part('JinnuQuiver', 'hips', 'Gear')
HQT, HQB = Vector((-0.268, 0.158, 1.060)), Vector((-0.110, 0.212, 0.760))
MHQ = frame(HQB, HQT - HQB, (1, 0, 0.4))                                                             # local z = 往箙口, local x = 盒子的寬
HQL = (HQT - HQB).length
BW, BD = 0.118, 0.070
box(P, (0, 0, HQL / 2), (BW, BD, HQL), 'case_l', M=MHQ)
box(P, (0, 0, 0.022), (BW + 0.010, BD + 0.010, 0.050), 'bronze', M=MHQ)                               # 箙底的銅包
box(P, (0, 0, HQL - 0.012), (BW + 0.010, BD + 0.010, 0.026), 'bronze', M=MHQ)                         # 箙口的銅箍
box(P, (0, 0, HQL + 0.001), (BW - 0.012, BD - 0.012, 0.004), 'leather_dark', M=MHQ)                   # 箙口裡面是暗的
for z in (HQL * 0.38, HQL * 0.70):
    box(P, (0, 0, z), (BW + 0.006, BD + 0.006, 0.022), 'leather_dark', M=MHQ)
for sx in (-1, 1):
    for z in (0.022, HQL - 0.012):
        stud(P, MHQ @ Vector((sx * (BW / 2 - 0.016), -(BD / 2 + 0.005), z)), MHQ.to_3x3() @ Vector((0, -1, 0)), MHQ.to_3x3() @ Vector((0, 0, 1)), 0.0040, 'stud')
for k in range(10):                                                                                  # 弩矢: 比箭短, 露出箭羽
    Ma = MHQ @ T(-0.042 + 0.0093 * k + HNR.uniform(-0.003, 0.003), HNR.uniform(-0.018, 0.018), HQL - 0.26) @ Rx(HNR.uniform(-4, 4), 4) @ Ry(HNR.uniform(-5, 5), 4)
    alen = 0.26 + HNR.uniform(0.115, 0.160)
    loft(P, [(0, 0, 0, 0.0036, 0.0036), (0, 0, alen, 0.0036, 0.0036), (0, 0, alen + 0.006, 0.0044, 0.0044)], 'wood', seg=6, M=Ma)
    for q in range(3):
        Mf = Ma @ Rz(120 * q + 20 * k, 4)
        vs = [P.bm.verts.new(Mf @ Vector(c)) for c in ((0, 0.0036, alen - 0.095), (0, 0.015, alen - 0.078), (0, 0.015, alen - 0.018), (0, 0.0036, alen - 0.008))]
        _finish(P, [P.bm.faces.new(vs)], 'fletch', False)
for q0, q1 in ((HQT.lerp(HQB, 0.12), Vector((-0.178, 0.118, 1.040))), (HQT.lerp(HQB, 0.58), Vector((-0.124, 0.150, 1.025)))):    # 掛在腰帶上的兩條短帶
    tube(P, [q0 + Vector((0, -0.040, 0.010)), q0.lerp(q1, 0.5) + Vector((0, -0.020, 0.0)), q1], [(0.0022, 0.0090)] * 3, 'leather', seg=6, up=(0, 1, 0))

# --- 皮履: 取靴子腳踝以下的部分, 鞋口收在行縢裡 ---
_bz = BOOT['v'][BOOT['f']][:, :, 2].max(axis=1)
for s in (1, -1):
    sfx = '.L' if s > 0 else '.R'
    P = part('JinnuShoe' + sfx, wfn=leg_w(sfx))
    add_mesh(P, BOOT, 'boot_l', mats=['boot_l', 'leather_dark'], fmask=_bz < 0.150, mirror=s < 0)

# --- 強弩 ---
P = part('Jin_Nu', 'prop.R', 'Weapons')
NUS = 1.28
MCH = MC @ Matrix.Scale(NUS, 4)
crossbow(P, MCH, SR=(GRIP_R - 0.001) / NUS, bolt=False)
for z in (0.20, 0.30, 0.385):                                                                        # 弩臂上的銅飾與纏繩
    band(P, (0, 0.006), z - 0.010, z + 0.010, 0.0190, 0.0250, 'bronze' if z < 0.38 else 'leather_dark', M=MCH, seg=20, n=2.6)
box(P, (0, 0.006, -0.128), (0.030, 0.036, 0.014), 'bronze', M=MCH)                                   # 弩臂後端的銅鐏
for sx in (-1, 1):                                                                                   # 弩機兩側的銅護片
    box(P, (sx * 0.0190, 0.014, 0.110), (0.003, 0.030, 0.090), 'bronze', M=MCH)
    for f in (0.24, 0.70):                                                                           # 弓臂上加纏兩道
        x_ = sx * 0.37 * f
        z_ = 0.43 - 0.14 * f ** 1.7
        for k in range(4):
            tube(P, [(x_ + sx * 0.006 * k, 0.006, z_ - 0.0040 * k), (x_ + sx * 0.006 * (k + 0.8), 0.006, z_ - 0.0040 * (k + 0.8))],
                 [(0.0175 - 0.008 * f, 0.0115 - 0.005 * f)] * 2, 'leather_dark', seg=10, up=(0, 1, 0), M=MCH)


def shade_han():
    for n, w in (('han_robe', 260), ('han_trim', 280)):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80, ao=0.65, weave=w)
    shade('han_trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('han_wrap', var=0.16, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.25, mud=0.50, ao=0.70, weave=300)
    for n in ('han1', 'han2', 'han3'):
        shade(n, var=0.30, nscale=70, bump=0.45, bscale=380, rvar=0.18, bevel=0.0012, island=0.16, dirt=0.40, ao=0.80, edge=((0.20, 0.12, 0.07), 0.4))
    shade('han_lace', var=0.22, nscale=60, bump=0.6, bscale=900, rvar=0.05, dirt=0.35, ao=0.5)
    shade('han_rim', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.7, edge=((0.28, 0.16, 0.09), 0.5))
    shade('han_cap', var=0.32, nscale=30, bump=0.50, bscale=360, rvar=0.18, bevel=0.0015, dirt=0.32, ao=0.7, edge=((0.22, 0.13, 0.08), 0.5))
