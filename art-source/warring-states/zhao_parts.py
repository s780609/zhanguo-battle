# 趙國胡服騎射的零件 —— 由 build_bu_zu.py exec (排在所有既有零件之後, 不影響它們的幾何與烘好的貼圖)
# 部件: ZhaoCap (毛邊皮帽, head 骨) / ZhaoTorso (袍的肩領 + 整片皮甲 + 交叉背帶, 半硬) /
#       ZhaoSkirt.L/R (及膝的袍襬, tasset 骨) / ZhaoFlap_Front/Back (前後開衩處的內襬, flap 骨)
# 其餘沿用灰綠袍系列: QinBracer (皮護臂) / CavBoot (長靴) / Quiver (掛在腰帶上的箭箙) / Bow
mat('zcuir', (0.150, 0.070, 0.038), 0.55)        # 整片的熟皮甲
mat('zcap', (0.088, 0.048, 0.030), 0.62)         # 皮帽
mat('fur', (0.520, 0.440, 0.320), 0.98)          # 帽沿與護耳的毛皮
mat('zband', (0.090, 0.100, 0.088), 0.92)        # 帽後的繫帶
ZR = random.Random(77)                           # 自己的亂數, 不動全域的亂數序列

# ----------------------------------------------------------------------------
# 毛邊皮帽: 四片縫合的帽頂, 額前一圈毛皮, 兩側護耳, 腦後的護頸, 一條布帶繞到腦後打結
# ----------------------------------------------------------------------------
P = part('ZhaoCap', 'head', 'Gear')
CAPD = [(1.648, 0.1010, 0.1170), (1.676, 0.0990, 0.1145), (1.700, 0.0925, 0.1070), (1.720, 0.0805, 0.0930), (1.736, 0.0640, 0.0735),
        (1.747, 0.0450, 0.0510), (1.754, 0.0240, 0.0270), (1.757, 0.0080, 0.0090)]
loft(P, [(0, HY, z, rx, ry) for z, rx, ry in CAPD], 'zcap', seg=40, caps=(False, True), M=HM)


def zc_pt(a, z, off=0.0):
    rx, ry = lerp_tab(CAPD, z)
    return HM @ Vector(((rx + off) * cos(a), HY + (ry + off) * sin(a), z))


for a_deg in (-90, 0, 90, 180):                                                                      # 四道縫合的皮條
    pts = [zc_pt(radians(a_deg), z, 0.0016) for z in (1.7565, 1.752, 1.745, 1.735, 1.720, 1.700, 1.684)]
    nr = [cap_nrm(q) for q in pts]
    ribbon(P, pts, nr, 0.010, 0.0030, 'zcap')
    for sd in (-1, 1):
        stitch_line(P, pts, nr, lift=0.0002, side=sd * 0.0075)
sphere(P, HM @ Vector((0, HY, 1.758)), 0.0075, 'zcap', seg=10, rings=6, scale=(1, 1, 0.55))           # 帽頂的鈕


def fur_roll(P, pts, out, r, tuft=3):
    """一圈毛皮: 粗細不勻的管子, 外面再長一層短毛束 (輪廓才會毛茸茸的)"""
    n = len(pts)
    rad = [r * (1 + 0.16 * sin(k * 2.1) + 0.10 * sin(k * 5.3 + 1.0)) for k in range(n)]
    tube(P, pts, rad, 'fur', seg=10)
    for k in range(n - 1):
        for _ in range(tuft * 3):
            t = ZR.random()
            c, o, rr = Vector(pts[k]).lerp(Vector(pts[k + 1]), t), Vector(out[k]).lerp(Vector(out[k + 1]), t), rad[k]
            d = (o + Vector((ZR.uniform(-1, 1), ZR.uniform(-1, 1), ZR.uniform(-1.0, 0.8))) * 0.95).normalized()
            if d.dot(o) < -0.15:
                continue
            b = c + d * rr * 0.80
            L = ZR.uniform(0.0045, 0.0105)
            tube(P, [b, b + d * L * 0.55 + Vector((0, 0, -0.0010)), b + d * L + Vector((0, 0, -0.0035))], [0.0034, 0.0024, 0.0004], 'fur', seg=4)


def S_nape(u, v, off=0.0):
    """腦後的護頸: 由兩鬢繞到腦後, 往下略張"""
    a = AV0 + (AV1 - AV0) * u
    z = 1.652 - 0.072 * v
    k = 0.003 + 0.011 * max(v, 0.0) ** 1.2 + off
    return HM @ Vector(((0.1015 + k) * cos(a), HY + 0.003 * v + (0.1175 + k) * sin(a), z))


sheet(P, S_nape, 44, 6, 'zcap', thick=0.004)
pts = [S_nape(k / 44, 1.0, 0.004) for k in range(45)]
fur_roll(P, pts, [(q - HM @ Vector((0, HY, 1.58))).normalized() for q in pts], 0.0110, 3)
for s in (1, -1):                                                                                    # 護耳: 皮面, 邊緣露出裡面的毛
    S = S_earflap(s)
    sheet(P, S, 10, 14, 'zcap', thick=0.004 * s)
    rim = [S(0, k / 14) for k in range(2, 15)] + [S(k / 6, 1.0) for k in range(1, 6)] + [S(1, 1 - k / 14) for k in range(0, 13)]
    out = [(q - HM @ Vector((0, HY, (HM.inverted() @ q).z))).normalized() for q in rim]
    fur_roll(P, [q + n * 0.001 for q, n in zip(rim, out)], out, 0.0100, 3)
    q = S(0.5, 0.30)
    n = HR @ Vector((s * cos(radians(-24)), sin(radians(-24)), 0))
    stud(P, q + n * 0.0045, n, Vector((0, 0, 1)), 0.0040, 'stud')
    tip = S(0.5, 0.97)                                                                               # 頷下的繫繩
    tube(P, [tip, HL(s * 0.058, -0.045, -0.109), HL(s * 0.032, -0.059, -0.123), HL(s * 0.005, -0.066, -0.129)], 0.0024, 'wcord', seg=6)
pts = [zc_pt(radians(a), 1.654, 0.0075) for a in [-140 + 100 * k / 30 for k in range(31)]]            # 額前的毛邊
fur_roll(P, pts, [(q - HM @ Vector((0, HY, 1.654))).normalized() for q in pts], 0.0160, 4)
loft(P, [(0, HY, 1.664, 0.1032, 0.1192), (0, HY, 1.666, 0.1050, 0.1210), (0, HY, 1.684, 0.1035, 0.1193), (0, HY, 1.686, 0.1010, 0.1168)],
     'zband', seg=40, caps=(False, False), M=HM)                                                     # 繞帽一圈的布帶
KB = HM @ Vector((0, HY + 0.1215, 1.675))
sphere(P, KB, 0.013, 'zband', seg=10, rings=6, scale=(1.35, 0.75, 1.0))                              # 腦後的結與兩條帶尾
for sg in (1, -1):
    pts = [HM @ Vector((sg * x, HY + y, z)) for x, y, z in ((0.006, 0.126, 1.670), (0.014, 0.140, 1.640), (0.020, 0.152, 1.600),
                                                            (0.025, 0.158, 1.565), (0.029, 0.154, 1.530), (0.034 + 0.004 * sg, 0.146, 1.492))]
    ribbon(P, pts, [Vector((0.2 * sg, 1, 0.15)).normalized()] * 6, 0.020, 0.003, 'zband')

# ----------------------------------------------------------------------------
# 軀幹: 袍的肩領 + 整片皮甲 (胸背相連, 兩脅用皮帶繫合) + 前後交叉的背帶
# ----------------------------------------------------------------------------
P = part('ZhaoTorso', 'chest')
P.soft = torso_w
shoulder_cloth(P, 'robe')
collar(P, 'linen', 'robe', slim=0.80)
CO = 0.0105                                                                                          # 皮甲離身體表面的高度


def zring(z, off):
    rx, ry, cy = lerp_tab(TORSO, z)
    return (0, cy, z, rx + off, ry + off)


loft(P, [zring(1.367, 0.001), zring(1.363, CO - 0.002), zring(1.356, CO)] + [zring(z, CO) for z in (1.320, 1.285, 1.250, 1.215, 1.180, 1.145,
                                                                                                    1.110, 1.075, 1.050)]
     + [zring(1.030, CO - 0.0005), zring(1.018, CO - 0.004), zring(1.012, 0.001)], 'zcuir', seg=64, n=NT, caps=(False, False))
for z, w in ((1.359, 0.017), (1.060, 0.015)):                                                        # 上下緣包邊
    loop = [torso_at(k / 72, z, CO + 0.0035) for k in range(72)]
    bound_strap(P, loop, [Vector((q.x, q.y, 0)).normalized() for q in loop], w, 0.006, 'bz_rim', closed=True)
for a in (0.0, pi):                                                                                  # 兩脅的接縫與三道繫帶
    zs = [1.345 - 0.270 * k / 12 for k in range(13)]
    pts = [torso_ang(a, z, CO + 0.003) for z in zs]
    nr = [torso_nrm(a, z) for z in zs]
    bound_strap(P, pts, nr, 0.022, 0.004, 'bz_rim')
    for z in (1.290, 1.210, 1.130):
        seg_ = [torso_ang(a + da, z, CO + 0.0065) for da in (-0.20, -0.10, 0.0, 0.10, 0.20)]
        ribbon(P, seg_, [torso_nrm(a + da, z) for da in (-0.20, -0.10, 0.0, 0.10, 0.20)], 0.015, 0.0035, 'leather')
        n = torso_nrm(a, z)
        box(P, (0, 0, 0), (0.020, 0.022, 0.006), 'bronze', M=frame(torso_ang(a, z, CO + 0.0085), n, (0, 0, 1)))
shoulder_straps(P, 'leather', studs=True)


def spt_nrm(x, z, front, off):
    e = 1e-3
    n = (strap_pt(x + e, z, front, off) - strap_pt(x - e, z, front, off)).cross(strap_pt(x, z + e, front, off) - strap_pt(x, z - e, front, off))
    n.normalize()
    return n if (n.y < 0) == front else -n


for front in (True, False):                                                                          # 交叉背帶: 由肩帶下端斜到對側腰際
    for s, lift in ((1, 0.0), (-1, 0.0048)):
        pts, nr = [], []
        for k in range(33):
            t = k / 32
            x, z = s * (0.112 - 0.262 * t), 1.352 - 0.296 * t
            off = CO + 0.0040 + lift * math.exp(-((t - 0.43) / 0.16) ** 2)
            pts.append(strap_pt(x, z, front, off))
            nr.append(spt_nrm(x, z, front, off))
        bound_strap(P, pts, nr, 0.026, 0.0045, 'leather')
        if s < 0:                                                                                    # 壓在上面的那條有帶扣
            q, n, tg = pts[7], nr[7], (pts[8] - pts[6]).normalized()
            M = frame(q + n * 0.0035, n, tg)
            box(P, (0, 0, 0), (0.030, 0.036, 0.007), 'bronze', M=M)
            box(P, (0, 0, 0.001), (0.016, 0.022, 0.008), 'leather_dark', M=M)
    qc, nc = strap_pt(0.0, 1.352 - 0.296 * 0.4275, front, CO + 0.0105), spt_nrm(0.0, 1.225, front, CO)
    stud(P, qc, nc, Vector((0, 0, 1)), 0.0085, 'bronze', seg=10)                                     # 交叉處的銅泡

# ----------------------------------------------------------------------------
# 袍襬: 及膝, 前後開衩 (騎馬時分向兩側), 開衩裡面另有一片內襬
# ----------------------------------------------------------------------------
ZSK = [(1.000, 0.1745, 0.1325, 0.0), (0.930, 0.1870, 0.1470, -0.001), (0.800, 0.2030, 0.1630, -0.004), (0.500, 0.2200, 0.1840, -0.008)]


def zhao_hem(a0, a1, z0, z1, seed, off=0.0):
    def S(u, v):
        th = a0 + (a1 - a0) * u
        z = z0 + (z1 - z0) * v
        rx, ry, cy = lerp_tab(ZSK, z)
        k = 1 + (0.008 + 0.072 * v) * folds(th, z, 9, seed) + 0.010 * v * sin(th * 31 + seed)
        x, y = se(th, (rx + off) * k, (ry + off) * k, NT)
        return Vector((x, cy + y, z - 0.012 * v * (0.5 + 0.5 * sin(th * 7 + seed))))
    return S


for s in (1, -1):
    P = part('ZhaoSkirt' + ('.L' if s > 0 else '.R'), 'tasset' + ('.L' if s > 0 else '.R'))
    a0, a1 = (-pi / 2, pi / 2) if s > 0 else (pi / 2, 3 * pi / 2)
    sheet(P, zhao_hem(a0, a1, 0.993, 0.520, 1.7 * s), 60, 32, 'robe', thick=-0.003)
for nm, bn, a_c in (('ZhaoFlap_Front', 'flap_front', -pi / 2), ('ZhaoFlap_Back', 'flap_back', pi / 2)):
    P = part(nm, bn)
    sheet(P, zhao_hem(a_c - 0.55, a_c + 0.55, 0.985, 0.530, 3.0 + a_c, -0.010), 28, 30, 'robe', thick=-0.003)


# ----------------------------------------------------------------------------
# 騎射的姿勢
# ----------------------------------------------------------------------------
def pose_ride_bow(aim=False, turn=34.0):
    """騎姿持弓: aim=False 左手提弓垂在馬頸左側、右手執韁; aim=True 放開韁繩, 上身轉向左前方開弓"""
    p = pose_ride()
    if aim:
        b = pose_bow(True)
        for k, v in b.items():
            if k.split('.')[0] in ('upper_arm', 'forearm', 'hand', 'prop', 'pauldron', 'fingers', 'thumb'):
                p[k] = v
        p['spine'] = Rx(3) @ Rz(turn * 0.45)
        p['chest'] = Rz(turn * 0.55 - 10)
        p['neck'] = Rz(11)                                  # 臉轉向箭的方向
        p['head'] = Rz(13)
    else:
        arm_pose(p, 1, (0.22, -0.10, -1.0), (0.16, -0.80, -0.42), (0.10, -0.40, 1.0))
        arm_pose(p, -1, (-0.16, -0.12, -1.0), (0.22, -0.90, -0.05), (0.3, -0.25, 1.0))
    return p


def shade_zhao():
    shade('zcuir', var=0.34, nscale=11, bump=0.50, bscale=260, rvar=0.20, bevel=0.0015, dirt=0.38, ao=0.75, edge=((0.26, 0.15, 0.085), 0.45),
          second=((0.080, 0.040, 0.024), 0.62, 0.0, 0.58))
    shade('zcap', var=0.32, nscale=22, bump=0.50, bscale=300, rvar=0.18, bevel=0.0012, dirt=0.32, ao=0.7, edge=((0.22, 0.13, 0.08), 0.5))
    shade('fur', var=0.40, nscale=160, bump=1.5, bscale=1900, rvar=0.02, dirt=0.12, ao=0.60)
    shade('zband', var=0.18, nscale=25, bump=1.0, bscale=1200, rvar=0.03, dirt=0.20, ao=0.6, weave=320)
