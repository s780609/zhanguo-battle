# 燕國北騎 (refs/yan_beiqi.jpg) 的零件 —— 由 build_bu_zu.py 以 exec 載入 (接在韓國零件之後, 用自己的亂數)
#   身體、編綴的身甲、護臂、長靴、箭箙沿用灰綠袍系列; 換色版 (core.PALETTES['yan']): 深灰的袍、玄色的褲。
#   YanCap             尖頂皮帽: 四片縫合、額前一圈厚毛皮、兩側護耳、腦後的護頸
#   YanFur             毛領與兩個袖籠的毛邊 (背心式的甲露出裡面的皮裘)
#   YanBelt            甲下緣的一圈毛、釘圓銅牌的皮帶、右前的皮囊
#   YanSkirt.L/R、YanFlap_Front/Back   及膝的袍襬, 下緣和前襟滾毛邊, 前後開衩
#   YanCuff.L/R        護臂兩端的毛邊      YanBootFur.L/R   靴口的毛邊
YR = random.Random(419)
mat('yan_coat', (0.060, 0.062, 0.066), 0.95)      # 深灰的袍
mat('yan_trous', (0.028, 0.028, 0.031), 0.94)     # 玄色的褲
mat('yan_cap', (0.078, 0.052, 0.038), 0.62)       # 皮帽
mat('yan_fur', (0.300, 0.262, 0.210), 0.98)       # 灰褐的毛皮
YAN_REMAP = {'robe': 'yan_coat', 'robe_sk': 'yan_coat', 'robe_alt': 'yan_coat', 'robe_col': 'yan_coat', 'robe_hem': 'yan_coat', 'trous': 'yan_trous'}


def yfur(P, pts, out, r, tuft=3, closed=False):
    """一圈毛皮: 粗細不勻的管子, 外面再長一層短毛束"""
    pts, out = [Vector(q) for q in pts], [Vector(q) for q in out]
    n = len(pts)
    rad = [r * (1 + 0.16 * sin(k * 2.1) + 0.10 * sin(k * 5.3 + 1.0)) for k in range(n)]
    if closed:
        rad[-1] = rad[0]
    tube(P, pts[:-1] if closed else pts, rad[:-1] if closed else rad, 'yan_fur', seg=10, closed=closed)
    for k in range(n - 1):
        for _ in range(tuft * 3):
            t = YR.random()
            c, o, rr = pts[k].lerp(pts[k + 1], t), out[k].lerp(out[k + 1], t), rad[k]
            d = (o + Vector((YR.uniform(-1, 1), YR.uniform(-1, 1), YR.uniform(-1.0, 0.8))) * 0.95).normalized()
            if d.dot(o) < -0.15:
                continue
            b = c + d * rr * 0.80
            L = YR.uniform(0.0045, 0.0105) * (r / 0.012) ** 0.5
            tube(P, [b, b + d * L * 0.55 + Vector((0, 0, -0.0010)), b + d * L + Vector((0, 0, -0.0035))], [0.0034, 0.0024, 0.0004], 'yan_fur', seg=4)


# --- 尖頂毛邊皮帽 ---
P = part('YanCap', 'head', 'Gear')
YCAP = [(1.648, 0.1010, 0.1170), (1.682, 0.0988, 0.1142), (1.712, 0.0905, 0.1045), (1.738, 0.0760, 0.0875), (1.760, 0.0570, 0.0650),
        (1.779, 0.0370, 0.0415), (1.794, 0.0200, 0.0220), (1.804, 0.0085, 0.0092), (1.808, 0.0020, 0.0022)]
loft(P, [(0, HY, z, rx, ry) for z, rx, ry in YCAP], 'yan_cap', seg=40, caps=(False, True), M=HM)


def yc_pt(a, z, off=0.0):
    rx, ry = lerp_tab(YCAP, z)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a), z))


for a_deg in (-90, 0, 90, 180):                                                                      # 四道縫合的皮條
    pts = [yc_pt(radians(a_deg), z, 0.0016) for z in (1.806, 1.796, 1.780, 1.760, 1.738, 1.712, 1.690)]
    nr = [cap_nrm(q) for q in pts]
    ribbon(P, pts, nr, 0.010, 0.0030, 'yan_cap')
    for sd in (-1, 1):
        stitch_line(P, pts, nr, lift=0.0002, side=sd * 0.0075)
sphere(P, HM @ Vector((0, HY, 1.809)), 0.0062, 'yan_cap', seg=10, rings=6, scale=(1, 1, 1.25))        # 帽尖的鈕
_a = [radians(-180 + 360 * k / 48) for k in range(49)]
for z_, off_, r_ in ((1.660, 0.0100, 0.0210), (1.688, 0.0080, 0.0165)):                               # 額前到腦後的一圈厚毛皮 (兩層疊成寬邊)
    pts = [yc_pt(a, z_, off_) for a in _a]
    yfur(P, pts, [(q - HM @ Vector((0, HY, z_))).normalized() for q in pts], r_, 4, closed=True)
sheet(P, S_nape, 44, 6, 'yan_cap', thick=0.004)                                                      # 護頸 (和趙國皮帽同一個曲面)
pts = [S_nape(k / 44, 1.0, 0.004) for k in range(45)]
yfur(P, pts, [(q - HM @ Vector((0, HY, 1.58))).normalized() for q in pts], 0.0120, 3)
for s in (1, -1):                                                                                    # 護耳: 皮面, 邊緣露出裡面的毛
    S = S_earflap(s)
    sheet(P, S, 10, 14, 'yan_cap', thick=0.004 * s)
    rim = [S(0, k / 14) for k in range(2, 15)] + [S(k / 6, 1.0) for k in range(1, 6)] + [S(1, 1 - k / 14) for k in range(0, 13)]
    out = [(q - HM @ Vector((0, HY, (HM.inverted() @ q).z))).normalized() for q in rim]
    yfur(P, [q + n * 0.001 for q, n in zip(rim, out)], out, 0.0105, 3)
    tip = S(0.5, 0.97)                                                                               # 頷下的繫繩
    tube(P, [tip, HL(s * 0.058, -0.045, -0.109), HL(s * 0.032, -0.059, -0.123), HL(s * 0.005, -0.066, -0.129)], 0.0024, 'wcord', seg=6)
for sg in (1, -1):                                                                                   # 腦後垂下的兩條皮繩
    pts = [HM @ Vector((sg * x, HY + y, z)) for x, y, z in ((0.008, 0.119, 1.690), (0.014, 0.138, 1.650), (0.018, 0.150, 1.605), (0.022, 0.154, 1.560))]
    ribbon(P, pts, [Vector((0.2 * sg, 1, 0.15)).normalized()] * 4, 0.012, 0.003, 'leather_dark')

# --- 毛領與袖籠的毛邊 ---
P = part('YanFur', 'chest')
_a = [2 * pi * k / 36 for k in range(37)]
pts = [torso_ang(a, 1.452 + 0.012 * sin(a), 0.004) for a in _a]                                      # 毛領: 繞頸根一圈, 前低後高
yfur(P, pts, [(Vector((q.x, q.y - 0.012, 0)).normalized() + Vector((0, 0, 0.5))).normalized() for q in pts], 0.0200, 4, closed=True)
for s in (1, -1):
    c = Vector((s * (SH - 0.030), 0.004, AZ - 0.004))
    pts = [c + Vector((s * 0.022 * cos(t), 0.074 * sin(t), -0.082 * cos(t))) for t in _a]            # 袖籠: 上端貼著肩帶外側, 下端在腋下
    yfur(P, pts, [(q - c + Vector((s * 0.03, 0, 0))).normalized() for q in pts], 0.0170, 4, closed=True)

# --- 腰帶 ---
P = part('YanBelt', 'hips')
_l = [Vector((*se_arc(k / 60, 0.1950, 0.1530, NT), 1.060)) for k in range(61)]                       # 甲下緣露出的一圈毛
yfur(P, _l, [Vector((q.x, q.y, 0)).normalized() for q in _l], 0.0130, 3, closed=True)
band(P, (0, 0), 0.992, 1.046, 0.1948, 0.1528, 'belt', seg=48, n=NT)
for z in (0.996, 1.042):
    loop = [Vector((*se_arc(k / 96, 0.1950, 0.1530, NT), z)) for k in range(97)]
    stitch_line(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], lift=0.0004)
for k in range(12):                                                                                  # 帶上的圓銅牌, 正前那一枚最大
    f = (k + 0.0) / 12 - 0.25
    q = Vector((*se_arc(f, 0.1960, 0.1540, NT), 1.019))
    n = Vector((q.x, q.y, 0)).normalized()
    big = k == 0
    Mk = frame(q, n)
    loft(P, [(0, 0, 0.000, 0.0245 if big else 0.0165, 0.0245 if big else 0.0165), (0, 0, 0.0050, 0.0230 if big else 0.0152, 0.0230 if big else 0.0152),
             (0, 0, 0.0075, 0.0150 if big else 0.0090, 0.0150 if big else 0.0090), (0, 0, 0.0085, 0.0030, 0.0030)], 'bronze', seg=16, M=Mk)
_pa = radians(-128)                                                                                  # 右前的皮囊
_pc = Vector((*se(_pa, 0.2075, 0.1660, NT), 0.930))
_pn = Vector((cos(_pa), sin(_pa) * 0.2075 / 0.1660, 0)).normalized()
MYP = Matrix((Vector((0, 0, 1)).cross(_pn), _pn, Vector((0, 0, 1)))).transposed().to_4x4()
MYP.translation = _pc
loft(P, [(0, 0.012, -0.048, 0.027, 0.008), (0, 0.016, -0.040, 0.036, 0.016), (0, 0.020, 0.000, 0.040, 0.020), (0, 0.019, 0.036, 0.039, 0.018),
         (0, 0.014, 0.046, 0.033, 0.011)], 'leather', seg=20, n=3.2, M=MYP)
loft(P, [(0, 0.020, 0.049, 0.0355, 0.0130), (0, 0.0225, 0.038, 0.0415, 0.0200), (0, 0.0235, 0.006, 0.0425, 0.0215),
         (0, 0.0245, -0.014, 0.0340, 0.0210), (0, 0.0250, -0.024, 0.0180, 0.0205)], 'leather_dark', seg=20, n=3.2, M=MYP,
     caps=(True, False), a0=radians(18), a1=radians(162))
stud(P, MYP @ Vector((0, 0.046, -0.016)), MYP.to_3x3() @ Vector((0, 1, 0)), Vector((0, 0, 1)), 0.0050, 'bronze')
for sx in (-0.021, 0.021):
    tube(P, [MYP @ Vector((sx, 0.004, 0.038)), MYP @ Vector((sx, -0.002, 0.062)), MYP @ Vector((sx, -0.006, 0.090))],
         [(0.0020, 0.0075)] * 3, 'leather_dark', seg=6, normals=[MYP.to_3x3() @ Vector((0, 1, 0))] * 3)

# --- 袍襬 ---
for s in (1, -1):
    P = part('YanSkirt' + ('.L' if s > 0 else '.R'), 'tasset' + ('.L' if s > 0 else '.R'))
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    S = zhao_hem(a0, a1, 0.993, 0.468, 1.7 * s)
    sheet(P, S, 60, 32, 'yan_coat', thick=-0.003)
    pts = [S(k / 40, 1.0) for k in range(41)]
    yfur(P, pts, [Vector((q.x, q.y, -0.05)).normalized() for q in pts], 0.0155, 3)                    # 下緣的毛邊
    if s > 0:                                                                                        # 左襟壓在上面, 前襟邊緣一道毛
        pts = [S(0.004, v) for v in [0.05 + 0.95 * k / 22 for k in range(23)]]
        yfur(P, pts, [Vector((-0.25, -1, 0)).normalized()] * 23, 0.0115, 3)
for nm, bn, a_c in (('YanFlap_Front', 'flap_front', -pi / 2), ('YanFlap_Back', 'flap_back', pi / 2)):
    P = part(nm, bn)
    sheet(P, zhao_hem(a_c - 0.55, a_c + 0.55, 0.985, 0.490, 3.0 + a_c, -0.010), 28, 30, 'yan_coat', thick=-0.003)

# --- 護臂與靴口的毛邊 ---
_a = [2 * pi * k / 20 for k in range(21)]
for s in (1, -1):
    sfx = '.L' if s > 0 else '.R'
    P = part('YanCuff' + sfx, 'forearm' + sfx)
    for x_, r_, fr_ in ((0.572, 0.054, 0.0120), (0.733, 0.040, 0.0105)):
        c = Vector((s * x_, 0.0, AZ))
        pts = [c + Vector((0, r_ * sin(t), -r_ * cos(t))) for t in _a]
        yfur(P, pts, [(q - c).normalized() for q in pts], fr_, 3, closed=True)
    P = part('YanBootFur' + sfx, 'shin' + sfx)
    c = Vector((s * 0.091, -0.002, 0.402))
    pts = [c + Vector((0.066 * cos(t), 0.066 * sin(t), 0.004 * sin(2 * t))) for t in _a]
    yfur(P, pts, [(q - c).normalized() for q in pts], 0.0170, 4, closed=True)


def shade_yan():
    shade('yan_coat', var=0.22, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.34, mud=0.80, ao=0.65, weave=240)
    shade('yan_trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('yan_cap', var=0.32, nscale=22, bump=0.50, bscale=300, rvar=0.18, bevel=0.0012, dirt=0.32, ao=0.7, edge=((0.22, 0.14, 0.09), 0.5))
    shade('yan_fur', var=0.40, nscale=160, bump=1.5, bscale=1900, rvar=0.02, dirt=0.14, ao=0.60)
