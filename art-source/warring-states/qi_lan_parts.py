# 齊國技擊 (藍袍版, refs/qi_jiji_v2.jpg) 的零件 —— 由 build_bu_zu.py 以 exec 載入 (接在楚國零件之後, 用自己的亂數)
#   身體、甲、左肩的披膊、護臂、箭箙、行縢、草鞋都沿用灰綠袍系列; 袍褲用換色版 (core.PALETTES['qilan']):
#   靛藍的袍、絳紅的領與右袖 (robe_alt)、藏青的褲。不戴冑, 右肩沒有披膊, 不穿甲裙。
#   JijiLanHair    束髮、髮髻、髮笄, 絳紅頭帶在腦後打結
#   JijiLanCrown   套在髮髻外的黑漆小冠、兩支插羽的銅管與白色的絨羽
#   JijiLanTails   兩根長雉尾 (獨立零件, 可以不放)
#   JijiLanSash    織紋腰帶、圓形銅帶扣、垂在右前的兩條紅帶
#   JijiLanSkirt.L/R、JijiLanFlap_Front/Back   及膝的袍襬, 紅緣, 前後開衩
#   Ji_Duan        短戟 (矛頭 + 月牙形的橫刃 + 背後的小枝, 全長約 1.75 公尺), 掛在 prop.R
LR = random.Random(211)
mat('lan_robe', (0.034, 0.050, 0.118), 0.95)      # 靛藍麻袍
mat('lan_red', (0.205, 0.032, 0.032), 0.95)       # 絳紅: 領、右袖、下襬的緣
mat('lan_trous', (0.018, 0.022, 0.048), 0.94)     # 藏青的褲
mat('lan_band', (0.240, 0.028, 0.026), 0.92)      # 絳紅頭帶、腰間垂下的紅帶
mat('lan_sash', (0.060, 0.078, 0.140), 0.92)      # 織紋腰帶: 藍灰底夾紅
mat('pheasant', (0.400, 0.275, 0.135), 0.80)      # 雉尾: 赭黃
mat('pheasant_d', (0.060, 0.036, 0.022), 0.82)    # 雉尾的深色橫斑
mat('lan_down', (0.600, 0.570, 0.500), 0.90)      # 羽根的白色絨羽
QILAN_REMAP = {'robe': 'lan_robe', 'robe_sk': 'lan_robe', 'robe_alt': 'lan_red', 'robe_col': 'lan_red', 'robe_hem': 'lan_red', 'trous': 'lan_trous'}

# --- 束髮與頭帶 ---
P = part('JijiLanHair', 'head', 'Gear')
HML = hair_fitted(P, band='lan_band', tails=True, pin=True)

# --- 小冠: 套住髮髻的一圈黑漆, 上下包銅邊 ---
P = part('JijiLanCrown', 'head', 'Gear')
_cy = 0.004
loft(P, [(0, _cy, 1.744, 0.0400, 0.0425), (0, _cy, 1.790, 0.0372, 0.0396), (0, _cy, 1.790, 0.0336, 0.0360), (0, _cy, 1.744, 0.0364, 0.0389)],
     'lacq_blk', seg=24, M=HML, caps=(False, False))
for z, k in ((1.744, 0.0048), (1.790, 0.0020)):
    tube(P, [HML @ Vector(((0.0352 + k) * cos(a), _cy + (0.0376 + k) * sin(a), z)) for a in [2 * pi * j / 28 for j in range(28)]], 0.0020, 'bronze',
         seg=6, closed=True)
stud(P, HML @ Vector((0, _cy - 0.0412, 1.768)), HML.to_3x3() @ Vector((0, -1, 0)), Vector((0, 0, 1)), 0.0058, 'bronze', seg=8)    # 冠前的銅泡
TAIL_BASE = {}
for sg in (1, -1):
    b0 = HML @ Vector((sg * 0.026, _cy + 0.008, 1.782))
    d0 = (HML.to_3x3() @ Vector((sg * 0.42, 0.22, 1.0))).normalized()
    tube(P, [b0, b0 + d0 * 0.016, b0 + d0 * 0.034], [0.0058, 0.0062, 0.0056], 'bronze', seg=10)                 # 插羽的銅管
    for k in range(5):                                                                                           # 羽根的白絨
        a = 2 * pi * k / 5
        o_ = Vector((cos(a), sin(a), 0)) * 0.006
        sphere(P, b0 + d0 * 0.040 + o_, 0.0085, 'lan_down', seg=8, rings=5, scale=(1.0, 1.0, 1.25))
    TAIL_BASE[sg] = (b0 + d0 * 0.036, d0)


# --- 雉尾 ---
def tail_feather(P, pts, face, width, period=5, dark=1):
    """一根長雉尾: 兩頭尖的薄帶, 每隔一段一道深色橫斑 (分段換材質), 中間一根羽軸"""
    n = len(pts) - 1
    nr, rad = [], []
    for i in range(n + 1):
        t = i / n
        tg = (pts[min(i + 1, n)] - pts[max(i - 1, 0)]).normalized()
        f = Vector(face) - tg * Vector(face).dot(tg)
        nr.append(f.normalized())
        w = width * min(1.0, (t / 0.08) ** 0.6) * (1 - 0.55 * t ** 2.4) * (1 + 0.05 * sin(t * 61)) if t > 0.015 else 0.0040
        rad.append((0.0010, max(w * min(1.0, (1 - t) / 0.07) ** 0.6, 0.0016)))
    i0 = 0
    while i0 < n:
        is_dark = (i0 % period) >= period - dark
        i1 = i0
        while i1 < n and ((i1 % period) >= period - dark) == is_dark:
            i1 += 1
        tube(P, pts[i0:i1 + 1], rad[i0:i1 + 1], 'pheasant_d' if is_dark else 'pheasant', seg=6, normals=nr[i0:i1 + 1], smooth=False,
             caps=(i0 == 0 or i1 == n))
        i0 = i1
    tube(P, [q + nr[i] * 0.0006 for i, q in enumerate(pts[:-2])], [0.0019 * (1 - 0.70 * i / n) for i in range(n - 1)], 'quill', seg=5)


P = part('JijiLanTails', 'head', 'Gear')
for sg in (1, -1):
    b0, d0 = TAIL_BASE[sg]
    ctl = [b0, b0 + d0 * 0.06] + [b0 + Vector((sg * x, y, z)) for x, y, z in ((0.045, 0.030, 0.150), (0.095, 0.060, 0.275), (0.170, 0.100, 0.365),
                                                                              (0.260, 0.145, 0.385), (0.345, 0.190, 0.330), (0.405, 0.228, 0.225),
                                                                              (0.440, 0.258, 0.100), (0.460, 0.280, -0.020))]
    tail_feather(P, cr_path(ctl, 11), (0.62 * sg, -0.78, 0.10), 0.0290 + 0.001 * sg)       # 羽面斜向外前方, 正面和側面都看得到寬度

# --- 織紋腰帶、帶扣、垂下的紅帶 ---
P = part('JijiLanSash', 'hips')
band(P, (0, 0), 0.990, 1.058, 0.1932, 0.1512, 'lan_sash', seg=48, n=NT)
for z in (0.9915, 1.0245, 1.0565):
    tube(P, [Vector((*se_arc(k / 72, 0.1942, 0.1522, NT), z)) for k in range(72)], 0.0030 if z != 1.0245 else 0.0022, 'lan_band', seg=6, closed=True)
MBL = T(0, -0.1552, 1.024) @ Rx(90, 4)                                                                # 帶扣: local z = 朝前
loft(P, [(0, 0, 0.000, 0.0345, 0.0345), (0, 0, 0.0070, 0.0330, 0.0330), (0, 0, 0.0100, 0.0255, 0.0255), (0, 0, 0.0085, 0.0180, 0.0180)],
     'bronze', seg=28, M=MBL)
sphere(P, (0, 0, 0.0080), 0.0135, 'bronze', seg=14, rings=6, scale=(1, 1, 0.55), M=MBL)
for k in range(8):
    _a = 2 * pi * k / 8
    stud(P, MBL @ Vector((0.0285 * cos(_a), 0.0285 * sin(_a), 0.0082)), Vector((0, -1, 0)), Vector((0, 0, 1)), 0.0026, 'bronze')
for pts_, w_ in (([(-0.052, -0.170, 1.000), (-0.074, -0.182, 0.955), (-0.086, -0.193, 0.880), (-0.092, -0.201, 0.790), (-0.096, -0.206, 0.715)], 0.046),
                 ([(-0.026, -0.171, 1.000), (-0.036, -0.184, 0.950), (-0.042, -0.194, 0.880), (-0.046, -0.201, 0.800)], 0.040)):
    ribbon(P, [Vector(q) for q in pts_], [Vector((-0.20, -1, 0.1)).normalized()] * len(pts_), w_, 0.004, 'lan_band')

# --- 袍襬: 及膝, 下緣和前中央的開衩滾紅邊; 開衩裡面另有一片內襬 (後面那片是紅的) ---
for s in (1, -1):
    P = part('JijiLanSkirt' + ('.L' if s > 0 else '.R'), 'tasset' + ('.L' if s > 0 else '.R'))
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    e_ = 0.085
    fa, fb, ma, mb = (a0, a0 + e_, a0 + e_, a1) if s > 0 else (a1 - e_, a1, a0, a1 - e_)
    sheet(P, zhao_hem(ma, mb, 0.993, 0.515, 1.7 * s), 56, 32, 'lan_robe', thick=-0.003, band=(0.915, 1.0, 'lan_red'))
    sheet(P, zhao_hem(fa, fb, 0.993, 0.515, 1.7 * s), 4, 32, 'lan_red', thick=-0.003)
for nm, bn, a_c, m_ in (('JijiLanFlap_Front', 'flap_front', -pi / 2, 'lan_robe'), ('JijiLanFlap_Back', 'flap_back', pi / 2, 'lan_red')):
    P = part(nm, bn)
    sheet(P, zhao_hem(a_c - 0.55, a_c + 0.55, 0.985, 0.525, 3.0 + a_c, -0.010), 28, 30, m_, thick=-0.003, band=(0.915, 1.0, 'lan_red'))

# --- 短戟 ---
P = part('Ji_Duan', 'prop.R', 'Weapons')
DTOP = 1.40 - POLE_BUTT
pole(P, MR, POLE_BUTT, DTOP, bands=(DTOP - 0.30, DTOP - 0.85))
loft(P, [(0, 0, DTOP - 0.190, SR + 0.0005, SR + 0.0005), (0, 0, DTOP - 0.184, SR + 0.0036, SR + 0.0036), (0, 0, DTOP - 0.010, SR + 0.0030, SR + 0.0030),
         (0, 0, DTOP + 0.050, 0.0110, 0.0110)], 'gold_b', seg=16, M=MR)                              # 骹
loft(P, [(0, 0, DTOP + 0.040, 0.0058, 0.0105), (0, 0, DTOP + 0.095, 0.0064, 0.0250), (0, 0, DTOP + 0.145, 0.0060, 0.0285),
         (0, 0, DTOP + 0.250, 0.0044, 0.0180), (0, 0, DTOP + 0.350, 0.0012, 0.0025)], 'gold_b', seg=8, M=MR, n=1.0, smooth=False)   # 刺
DZ = DTOP - 0.095
MDA = MR @ T(0, 0, DZ) @ Rx(-90, 4)                                                                   # local z = 橫出的方向, local y = 沿柄往下


def S_duan(u, v):
    th = radians(-34 + 96 * u)                                                                        # 月牙偏向下方, 像鉤
    r_in = 0.022 + 0.070 * abs(2 * u - 1) ** 1.7
    r = r_in + (0.132 - r_in) * v
    return MDA @ Vector((0, r * sin(th), 0.006 + r * cos(th)))


sheet(P, S_duan, 24, 7, 'gold_b', thick=0.0052, smooth=False)                                       # 月牙形的橫刃
loft(P, [(0, 0, 0.004, 0.0070, 0.0270), (0, 0, 0.034, 0.0058, 0.0235)], 'gold_b', seg=8, M=MDA, n=1.6, smooth=False)
MDB = MR @ T(0, 0, DZ) @ Rx(90, 4)                                                                    # 背後的小枝
loft(P, [(0, 0, 0.004, 0.0052, 0.0210), (0, 0.003, 0.042, 0.0042, 0.0150), (0, 0.010, 0.082, 0.0026, 0.0085), (0, 0.018, 0.108, 0.0008, 0.0018)],
     'gold_b', seg=8, M=MDB, n=1.0, smooth=False)
for z in (DTOP - 0.220, DTOP - 0.255):
    wrap_cord(P, MR, z)


def shade_qilan():
    for n, w in (('lan_robe', 260), ('lan_red', 280)):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80, ao=0.65, weave=w)
    shade('lan_trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('lan_band', var=0.18, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.20, ao=0.6, weave=320)
    shade('lan_sash', var=0.25, nscale=120, bump=1.3, bscale=800, rvar=0.04, dirt=0.25, ao=0.6, weave=130,
          second=((0.190, 0.034, 0.030), 0.92, 0.0, 0.54))
    for n in ('pheasant', 'pheasant_d'):
        shade(n, var=0.30, nscale=160, bump=0.5, bscale=1500, rvar=0.06, ao=0.4)
    shade('lan_down', var=0.20, nscale=300, bump=0.8, bscale=2000, rvar=0.05, ao=0.4)
