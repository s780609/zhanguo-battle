# 楚國犀甲兵的零件 —— 由 build_bu_zu.py 以 exec 載入 (接在齊國零件之後, 用自己的亂數, 不影響前面零件的形狀)
#   身體、身甲、冑、披膊沿用灰綠袍系列, 長甲裙、護臂、脛甲沿用秦銳士的; 全部用換色版 (core.PALETTES['chu']):
#   黑漆甲片、鎏金包邊、朱紅的袍、玄色的褲, 胸背有朱漆雲紋。漆面比皮甲亮, 所以粗糙度 / 金屬那張也重烘。
#   ChuCrest     冑上的朱漆脊與火焰形額飾      ChuAntlers  冑兩側的鹿角      ChuPlume  盔頂的朱紅長羽
#   ChuCollar    立起來的朱漆盆領              ChuSpaulder.L/R  蓋在披膊上的大片漆甲 (朱漆雲紋、鎏金邊)
#   ChuSash      朱紅腰帶與鎏金圓帶扣
#   Ji_Yue       帶鉞刃的長戟 (矛頭 + 月牙形鉞刃 + 背後的小枝, 朱漆柄、紅纓), 掛在 prop.R
CR = random.Random(173)
mat('chu_robe', (0.225, 0.026, 0.022), 0.95)      # 朱紅的袍
mat('chu_hem', (0.036, 0.024, 0.022), 0.94)       # 下襬的深色緣
mat('chu_trous', (0.022, 0.020, 0.023), 0.94)     # 玄色的褲
mat('chu1', (0.017, 0.015, 0.015), 0.30)          # 甲片: 黑漆犀皮
mat('chu2', (0.013, 0.012, 0.013), 0.34)
mat('chu3', (0.023, 0.018, 0.016), 0.28)
mat('chu_rim', (0.330, 0.225, 0.080), 0.40, 1.0)  # 鎏金的包邊
mat('chu_helm', (0.015, 0.013, 0.013), 0.28)      # 黑漆冑
mat('chu_red', (0.330, 0.028, 0.020), 0.28)       # 朱漆
mat('chu_paint', (0.017, 0.015, 0.015), 0.28)     # 黑漆地朱漆雲紋
mat('chu_sash', (0.250, 0.030, 0.026), 0.92)      # 朱紅腰帶
mat('antler', (0.200, 0.140, 0.085), 0.55)        # 鹿角
mat('chu_feather', (0.340, 0.030, 0.022), 0.80)   # 朱紅的羽
mat('chu_pole', (0.115, 0.017, 0.014), 0.34)      # 朱漆柄
mat('chu_tassel', (0.360, 0.030, 0.024), 0.85)    # 紅纓
CHU_REMAP = {'robe': 'chu_robe', 'robe_sk': 'chu_robe', 'robe_alt': 'chu_robe', 'robe_col': 'chu_robe', 'robe_hem': 'chu_hem', 'trous': 'chu_trous', 'bz1': 'chu1', 'bz2': 'chu2', 'bz3': 'chu3',
             'bz_rim': 'chu_rim', 'helm_d': 'chu_helm'}


def cr_path(pts, n=5):
    """Catmull-Rom 內插: 把幾個控制點變成平滑的路徑"""
    P_ = [Vector(pts[0])] + [Vector(q) for q in pts] + [Vector(pts[-1])]
    out = []
    for i in range(1, len(P_) - 2):
        for k in range(n):
            t = k / n
            out.append(0.5 * ((2 * P_[i]) + (-P_[i - 1] + P_[i + 1]) * t + (2 * P_[i - 1] - 5 * P_[i] + 4 * P_[i + 1] - P_[i + 2]) * t * t
                              + (-P_[i - 1] + 3 * P_[i] - 3 * P_[i + 1] + P_[i + 2]) * t ** 3))
    out.append(P_[-2].copy())
    return out


def taper(r0, r1, n, k=1.0):
    return [r0 + (r1 - r0) * (i / (n - 1)) ** k for i in range(n)]


# --- 冑上的朱漆脊與額飾 ---
P = part('ChuCrest', 'head', 'Gear')
_zs = (1.683, 1.700, 1.716, 1.730, 1.740, 1.7475)
_pts = [cap_pt(radians(-90), z, 0.0068) for z in _zs] + [HM @ Vector((0, HY, 1.7600))] + [cap_pt(radians(90), z, 0.0068) for z in reversed(_zs)]
ribbon(P, _pts, [cap_nrm(q) for q in _pts], 0.030, 0.0042, 'chu_red')                                # 由額到腦後的朱漆脊
for sx in (-0.0165, 0.0165):                                                                          # 脊兩側的鎏金線
    tube(P, [q + HR @ Vector((sx, 0, 0)) + cap_nrm(q) * 0.0016 for q in _pts], 0.0019, 'chu_rim', seg=5)
CBROW = [(-50, 1.681, 1.690), (-40, 1.681, 1.704), (-31, 1.681, 1.722), (-22, 1.681, 1.702), (-12, 1.681, 1.716), (0, 1.681, 1.750),
         (12, 1.681, 1.716), (22, 1.681, 1.702), (31, 1.681, 1.722), (40, 1.681, 1.704), (50, 1.681, 1.690)]


def S_cbrow(u, v, off=0.0072):
    d = -50 + 100 * u
    lo, hi = lerp_tab(CBROW, d)
    z = lo + (hi - lo) * v
    rx, ry = lerp_tab(DOME, z)
    a = radians(-90 + d)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a), z))


sheet(P, S_cbrow, 50, 5, 'chu_red', thick=0.0032)                                                     # 火焰形的額飾: 中間高、兩側各一小焰
tube(P, [S_cbrow(k / 50, 1.0) + cap_nrm(S_cbrow(k / 50, 1.0)) * 0.0022 for k in range(51)], 0.0024, 'chu_rim', seg=6)
tube(P, [S_cbrow(k / 50, 0.0) + cap_nrm(S_cbrow(k / 50, 0.0)) * 0.0022 for k in range(51)], 0.0024, 'chu_rim', seg=6)
_q = S_cbrow(0.5, 0.30)
sphere(P, _q + cap_nrm(_q) * 0.0035, 0.0090, 'chu_rim', seg=10, rings=6)
for uu in (0.19, 0.81):
    _q = S_cbrow(uu, 0.40)
    stud(P, _q + cap_nrm(_q) * 0.0034, cap_nrm(_q), Vector((0, 0, 1)), 0.0042, 'chu_rim')

# --- 鹿角 ---
P = part('ChuAntlers', 'head', 'Gear')
for s in (1, -1):
    _a = radians(-14) if s > 0 else radians(194)
    _b = cap_pt(_a, 1.716, -0.003)
    _o, _f, _u = HR @ Vector((s, 0, 0)), HR @ Vector((0, -1, 0)), HR @ Vector((0, 0, 1))

    def apt(o, f, u, b=_b, O=_o, F=_f, U=_u):
        return b + (O * o + F * f + U * u) * 1.18
    loft(P, [(0, 0, -0.004, 0.0135, 0.0135), (0, 0, 0.006, 0.0125, 0.0125), (0, 0, 0.012, 0.0100, 0.0100)], 'chu_rim', seg=12,
         M=frame(_b, _o * 0.75 + _u * 0.66, (0, 1, 0)))                                               # 角座
    main = cr_path([apt(0.000, 0.000, 0.000), apt(0.018, 0.002, 0.016), apt(0.036, 0.008, 0.046), apt(0.043, 0.012, 0.082),
                    apt(0.036, 0.008, 0.116), apt(0.022, 0.000, 0.146)], 5)
    tube(P, main, taper(0.0105, 0.0018, len(main), 0.85), 'antler', seg=8)
    for root, mid, tip, r0 in ((apt(0.036, 0.008, 0.046), apt(0.048, 0.030, 0.064), apt(0.050, 0.050, 0.092), 0.0058),      # 眉枝 (朝前)
                               (apt(0.043, 0.012, 0.082), apt(0.062, 0.010, 0.100), apt(0.076, 0.002, 0.128), 0.0050),      # 朝外的一枝
                               (apt(0.036, 0.008, 0.116), apt(0.040, -0.014, 0.134), apt(0.036, -0.030, 0.152), 0.0040)):   # 朝後的小枝
        tine = cr_path([root, mid, tip], 5)
        tube(P, tine, taper(r0 * 1.2, 0.0014, len(tine), 0.9), 'antler', seg=6)

# --- 盔頂的朱紅長羽 ---
P = part('ChuPlume', 'head', 'Gear')
loft(P, [(0, HY, 1.781, 0.0082, 0.0082), (0, HY + 0.002, 1.792, 0.0092, 0.0092), (0, HY + 0.006, 1.812, 0.0104, 0.0104),
         (0, HY + 0.007, 1.817, 0.0114, 0.0114), (0, HY + 0.008, 1.821, 0.0098, 0.0098)], 'chu_rim', seg=10, M=HM)      # 插羽的銅管
CF0 = HM @ Vector((0, HY + 0.007, 1.815))
for dx, dy, ln, wd, bx, bz in ((0.00, 0.22, 0.430, 0.0200, 0.00, -0.46), (-0.16, 0.34, 0.390, 0.0185, -0.10, -0.52),
                               (0.17, 0.40, 0.360, 0.0180, 0.12, -0.50), (-0.05, 0.62, 0.300, 0.0165, -0.04, -0.62),
                               (0.08, 0.05, 0.330, 0.0170, 0.05, -0.34), (0.22, 0.75, 0.230, 0.0150, 0.16, -0.70),
                               (-0.24, 0.80, 0.215, 0.0145, -0.18, -0.72)):
    d0 = Vector((dx, dy, 1.0)).normalized()
    side = Vector((1, 0, 0)) - d0 * d0.x
    feather(P, CF0 + d0 * 0.002, d0, (bx, 1.0, bz), ln, wd, (side.cross(d0)).normalized() * -1 + Vector((CR.uniform(-0.25, 0.25), 0, 0)),
            n=24, mats=('chu_feather', 'quill'))

# --- 立起來的朱漆盆領: 由肩上往外張, 喉前開口 ---
P = part('ChuCollar', 'chest')
CC0, CC1 = radians(-57), radians(237)


def S_cc(u, v, off=0.0):
    a = CC0 + (CC1 - CC0) * u
    e = min(u, 1 - u)
    zt = 1.497 + 0.028 * sstep(0.0, 0.30, e)
    zb = 1.452 + 0.006 * sstep(0.0, 0.10, e)
    z = zt + (zb - zt) * v
    r = 0.106 - 0.025 * max(v, 0.0) ** 0.8 + off
    return Vector((r * cos(a), 0.016 + (r + 0.006) * sin(a), z))


sheet(P, S_cc, 44, 6, 'chu_red', thick=0.0040)
_edge = [S_cc(k / 44, 0.0, 0.002) for k in range(45)]
tube(P, [S_cc(0.0, 1.0, 0.002)] + [S_cc(0.0, 0.5, 0.002)] + _edge + [S_cc(1.0, 0.5, 0.002)] + [S_cc(1.0, 1.0, 0.002)], 0.0036, 'chu_rim', seg=6)
tube(P, [S_cc(k / 44, 0.32, 0.0030) for k in range(45)], 0.0015, 'chu_rim', seg=5)                    # 領上的一道細金線
for uu in (0.04, 0.96):
    _q = S_cc(uu, 0.55, 0.004)
    stud(P, _q, Vector((_q.x, _q.y - 0.016, 0)).normalized(), Vector((0, 0, 1)), 0.0040, 'chu_rim')

# --- 蓋在披膊上的大片漆甲 ---
for s, sfx in ((1, '.L'), (-1, '.R')):
    P = part('ChuSpaulder' + sfx, 'shoulder' + sfx)                                                   # 綁在肩骨上: 手放下時仍然平蓋在肩上

    def S_sp(u, v, off=0.0, s=s):
        w = 0.104 * (1 - 0.12 * max(v, 0.0) ** 2.5) * (0.74 + 0.26 * sstep(0.0, 0.28, v))                       # 前後半寬: 靠頸的一端收窄
        y = (2 * u - 1) * w
        x = SH - 0.072 + 0.218 * v
        h = 0.100 - 0.034 * (y / 0.104) ** 2 + 0.026 * sstep(0.58, 1.0, v) ** 1.6 - 0.012 * (1 - v)   # 前後下彎, 外端上翹
        return Vector((s * x, y + 0.004, AZ + h + off))
    sheet(P, S_sp, 18, 16, 'chu_paint', thick=0.0060 * s)
    _per = ([(k / 18, 0.0) for k in range(18)] + [(1.0, k / 16) for k in range(16)] + [(1 - k / 18, 1.0) for k in range(18)]
            + [(0.0, 1 - k / 16) for k in range(16)])
    tube(P, [S_sp(u, v, -0.003) for u, v in _per], 0.0052, 'chu_rim', seg=6, closed=True)             # 鎏金邊
    for uu, vv in ((0.14, 0.12), (0.86, 0.12), (0.12, 0.90), (0.88, 0.90)):
        stud(P, S_sp(uu, vv, 0.0008), Vector((0, 0, 1)), Vector((1, 0, 0)), 0.0046, 'chu_rim')
    for uu in (0.30, 0.70):                                                                           # 把漆甲繫在肩帶上的兩條皮帶
        tube(P, [S_sp(uu, 0.06, -0.006), S_sp(uu, -0.10, -0.016), S_sp(uu, -0.26, -0.030)], [(0.0020, 0.0080)] * 3, 'leather_dark', seg=6,
             normals=[Vector((0, 0, 1))] * 3)

# --- 朱紅腰帶與鎏金帶扣 ---
P = part('ChuSash', 'hips')
band(P, (0, 0), 0.997, 1.053, 0.1926, 0.1506, 'chu_sash', seg=48, n=NT)
for z in (0.9985, 1.0515):
    tube(P, [Vector((*se_arc(k / 72, 0.1936, 0.1516, NT), z)) for k in range(72)], 0.0030, 'chu_rim', seg=6, closed=True)
MBK = T(0, -0.1545, 1.025) @ Rx(90, 4)                                                               # 帶扣: local z = 朝前
loft(P, [(0, 0, 0.000, 0.0370, 0.0370), (0, 0, 0.0075, 0.0355, 0.0355), (0, 0, 0.0105, 0.0280, 0.0280), (0, 0, 0.0090, 0.0200, 0.0200)],
     'chu_rim', seg=28, M=MBK)
sphere(P, (0, 0, 0.0085), 0.0150, 'chu_rim', seg=14, rings=6, scale=(1, 1, 0.55), M=MBK)
for k in range(10):
    _a = 2 * pi * k / 10
    stud(P, MBK @ Vector((0.0310 * cos(_a), 0.0310 * sin(_a), 0.0088)), Vector((0, -1, 0)), Vector((0, 0, 1)), 0.0026, 'chu_rim')

# --- 帶鉞刃的長戟 ---
P = part('Ji_Yue', 'prop.R', 'Weapons')
YTOP = 2.06 - POLE_BUTT
loft(P, [(0, 0, -POLE_BUTT + 0.06, SR, SR), (0, 0, YTOP, SR - 0.001, SR - 0.001)], 'chu_pole', seg=16, M=MR)
loft(P, [(0, 0, -POLE_BUTT, 0.004, 0.004), (0, 0, -POLE_BUTT + 0.05, SR + 0.002, SR + 0.002), (0, 0, -POLE_BUTT + 0.085, SR + 0.0025, SR + 0.0025),
         (0, 0, -POLE_BUTT + 0.09, SR + 0.0005, SR + 0.0005)], 'bronze', seg=16, M=MR)                # 鐏
for z in (YTOP - 0.42, YTOP - 0.48, YTOP - 1.05, YTOP - 1.62):                                        # 柄上的鎏金箍
    loft(P, [(0, 0, z - 0.014, SR + 0.0004, SR + 0.0004), (0, 0, z - 0.011, SR + 0.0026, SR + 0.0026), (0, 0, z + 0.011, SR + 0.0026, SR + 0.0026),
             (0, 0, z + 0.014, SR + 0.0004, SR + 0.0004)], 'chu_rim', seg=16, M=MR, caps=(False, False))
loft(P, [(0, 0, YTOP - 0.210, SR + 0.0005, SR + 0.0005), (0, 0, YTOP - 0.204, SR + 0.0036, SR + 0.0036), (0, 0, YTOP - 0.010, SR + 0.0030, SR + 0.0030),
         (0, 0, YTOP + 0.050, 0.0110, 0.0110)], 'gold_b', seg=16, M=MR)                             # 骹 (鉞刃和小枝都鑄在上面)
loft(P, [(0, 0, YTOP + 0.040, 0.0058, 0.0105), (0, 0, YTOP + 0.095, 0.0064, 0.0250), (0, 0, YTOP + 0.150, 0.0060, 0.0290),
         (0, 0, YTOP + 0.270, 0.0044, 0.0185), (0, 0, YTOP + 0.385, 0.0012, 0.0025)], 'gold_b', seg=8, M=MR, n=1.0, smooth=False)   # 刺
YZ = YTOP - 0.105
MYA = MR @ T(0, 0, YZ) @ Rx(-90, 4)                                                                   # local z = 橫出的方向, local y = 沿柄往下


def S_yue(u, v):
    th = radians((2 * u - 1) * 62)
    r_in = 0.024 + 0.100 * abs(2 * u - 1) ** 1.7
    r = r_in + (0.168 - r_in) * v
    return MYA @ Vector((0, r * sin(th), 0.006 + r * cos(th)))


sheet(P, S_yue, 28, 8, 'gold_b', thick=0.0056, smooth=False)                                        # 月牙形的鉞刃
loft(P, [(0, 0, 0.004, 0.0075, 0.0300), (0, 0, 0.040, 0.0060, 0.0260)], 'gold_b', seg=8, M=MYA, n=1.6, smooth=False)      # 刃和骹之間的頸
for yy in (-0.016, 0.016):
    stud(P, MYA @ Vector((0.0062, yy, 0.026)), MYA.to_3x3() @ Vector((1, 0, 0)), MYA.to_3x3() @ Vector((0, 0, 1)), 0.0040, 'chu_rim')
    stud(P, MYA @ Vector((-0.0062, yy, 0.026)), MYA.to_3x3() @ Vector((-1, 0, 0)), MYA.to_3x3() @ Vector((0, 0, 1)), 0.0040, 'chu_rim')
MYB = MR @ T(0, 0, YZ) @ Rx(90, 4)                                                                    # 背後的小枝
loft(P, [(0, 0, 0.004, 0.0056, 0.0230), (0, 0.004, 0.050, 0.0046, 0.0170), (0, 0.012, 0.100, 0.0030, 0.0100), (0, 0.022, 0.135, 0.0008, 0.0018)],
     'gold_b', seg=8, M=MYB, n=1.0, smooth=False)
ZT = YTOP - 0.235                                                                                     # 紅纓
loft(P, [(0, 0, ZT - 0.010, SR + 0.0030, SR + 0.0030), (0, 0, ZT + 0.004, SR + 0.0052, SR + 0.0052), (0, 0, ZT + 0.014, SR + 0.0030, SR + 0.0030)],
     'chu_rim', seg=14, M=MR)
for k in range(18):
    _a = 2 * pi * (k + CR.uniform(-0.3, 0.3)) / 18
    _l = CR.uniform(0.135, 0.185)
    _r = SR + 0.0040
    tube(P, [MR @ Vector((_r * cos(_a), _r * sin(_a), ZT - 0.004)), MR @ Vector((_r * 1.9 * cos(_a), _r * 1.9 * sin(_a), ZT - 0.045)),
             MR @ Vector((_r * 2.1 * cos(_a + 0.2), _r * 2.1 * sin(_a + 0.2), ZT - _l * 0.6)),
             MR @ Vector((_r * 1.7 * cos(_a + 0.3), _r * 1.7 * sin(_a + 0.3), ZT - _l))], [0.0030, 0.0036, 0.0032, 0.0012], 'chu_tassel', seg=5)


def chu_cloud(name, spots, plane='xz', freq=150.0, arms=2.0, width=0.30):
    """黑漆地上的朱漆雲紋: 在每個 (|x| 的中心, 另一軸的中心, 半徑) 畫一個渦卷, 接到 Base Color, 之後再呼叫 shade 疊上舊化"""
    m = MATS[name]
    nt = m.node_tree
    L = nt.links.new
    rgb = MAT_BASE[name][0]
    at = nt.nodes.new('ShaderNodeAttribute')
    at.attribute_name = 'rest_pos'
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
    ax = math('ABSOLUTE', sx.outputs['X'])
    other = sx.outputs['Z' if plane == 'xz' else 'Y']
    mask = None
    for cx, c2, rad in spots:
        a = math('SUBTRACT', ax, cx)
        b_ = math('SUBTRACT', other, c2)
        d = math('SQRT', math('ADD', math('MULTIPLY', a, a), math('MULTIPLY', b_, b_)))
        sp = math('SINE', math('SUBTRACT', math('MULTIPLY', d, freq), math('MULTIPLY', math('ARCTAN2', b_, a), arms)))
        line = math('GREATER_THAN', sp, 1 - 2 * width)
        ring = math('MULTIPLY', math('GREATER_THAN', d, rad * 0.90), math('LESS_THAN', d, rad))          # 外圈一道圓線
        f = math('MAXIMUM', math('MULTIPLY', line, math('LESS_THAN', d, rad * 0.80)), ring)
        mask = f if mask is None else math('MAXIMUM', mask, f)
    x = nt.nodes.new('ShaderNodeMix')
    x.data_type = 'RGBA'
    L(mask, x.inputs[0])
    x.inputs[6].default_value = (*rgb, 1)
    x.inputs[7].default_value = (0.300, 0.026, 0.018, 1)
    L(x.outputs[2], principled(m).inputs['Base Color'])


def shade_chu():
    for n in ('chu1', 'chu2', 'chu3'):                                                               # 胸前、背後各兩對渦卷
        chu_cloud(n, ((0.062, 1.312, 0.046), (0.050, 1.225, 0.036), (0.000, 1.270, 0.026)), freq=170.0)
        shade(n, var=0.26, nscale=70, bump=0.16, bscale=380, rvar=0.12, bevel=0.0012, island=0.12, dirt=0.30, ao=0.80,
              edge=((0.10, 0.05, 0.035), 0.35), coat=0.55)
    chu_cloud('chu_paint', ((SH + 0.040, 0.004, 0.068),), plane='xy', freq=110.0)
    shade('chu_paint', var=0.22, nscale=40, bump=0.10, bscale=300, rvar=0.12, bevel=0.0012, dirt=0.25, ao=0.6, coat=0.55)
    shade('chu_helm', var=0.24, nscale=30, bump=0.12, bscale=320, rvar=0.12, bevel=0.0015, dirt=0.25, ao=0.7, coat=0.55,
          edge=((0.10, 0.05, 0.035), 0.3))
    shade('chu_red', var=0.22, nscale=22, bump=0.10, bscale=260, rvar=0.14, bevel=0.0010, dirt=0.32, ao=0.6, coat=0.5, edge=((0.14, 0.04, 0.03), 0.35))
    shade('chu_rim', var=0.26, nscale=50, bump=0.20, bscale=420, rvar=0.15, bevel=0.0008, ao=0.6,
          second=((0.110, 0.075, 0.035), 0.62, 0.45, 0.40), edge=((0.70, 0.52, 0.20), 0.6))
    shade('chu_pole', var=0.22, nscale=20, bump=0.10, bscale=260, rvar=0.14, dirt=0.30, ao=0.5, coat=0.45, stretch=(1.0, 0.25, 1.0))
    for n, w in (('chu_robe', 260), ('chu_hem', 300), ('chu_sash', 330)):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80 if n != 'chu_sash' else 0.0, ao=0.65, weave=w)
    shade('chu_trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('antler', var=0.30, nscale=120, bump=0.6, bscale=700, rvar=0.10, dirt=0.35, ao=0.5, stretch=(1.0, 1.0, 0.25))
    shade('chu_feather', var=0.30, nscale=160, bump=0.5, bscale=1500, rvar=0.06, ao=0.4, stretch=(0.25, 1.4, 2.6),
          second=((0.050, 0.012, 0.010), 0.85, 0.0, 0.56))
    shade('chu_tassel', var=0.25, nscale=300, bump=0.6, bscale=2200, ao=0.5, dirt=0.25)
