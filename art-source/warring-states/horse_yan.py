# 燕國北騎的戰馬 (refs/yan_horse.jpg) —— 由 build_horse.py 在 UNIT=yan 時接在 horse_barding.py 之後 exec (沿用騎乘戰馬的鞍、攀胸、鞧帶)
#   YanTack        跟著馬身蒙皮的加件: 鞍韉邊緣的羊毛、鞍兩側的皮障泥、攀胸下的五枚銅鈴、帶上的方銅牌與垂飾、轡頭的銅泡
#   YanPack        固定在 body 骨上的行囊: 鞍後橫綁的氈卷、兩側的皮鞍囊
#   Stirrup.L/R    馬鐙與鐙革, 各有自己的骨頭 (stirrup.L / stirrup.R, 頭在鞍側的掛點), 上馬後把它轉向騎者的腳
YH = random.Random(521)
mat('h_fleece', (0.400, 0.360, 0.285), 0.98)     # 鞍韉邊的羊毛
mat('felt', (0.330, 0.290, 0.225), 0.97)         # 氈卷
mat('felt_d', (0.200, 0.172, 0.130), 0.97)


def out_of(q):
    return (q - in_back(q)).normalized()


def fleece(P, pts, out, r, tuft=3):
    pts, out = [Vector(q) for q in pts], [Vector(q) for q in out]
    rad = [r * (1 + 0.18 * sin(k * 2.1) + 0.10 * sin(k * 5.3 + 1.0)) for k in range(len(pts))]
    tube(P, pts, rad, 'h_fleece', seg=8)
    for k in range(len(pts) - 1):
        for _ in range(tuft * 3):
            t = YH.random()
            c, o = pts[k].lerp(pts[k + 1], t), out[k].lerp(out[k + 1], t)
            d = (o + Vector((YH.uniform(-1, 1), YH.uniform(-1, 1), YH.uniform(-1.2, 0.5))) * 0.9).normalized()
            if d.dot(o) < -0.1:
                continue
            b = c + d * rad[k] * 0.8
            L = YH.uniform(0.008, 0.018)
            tube(P, [b, b + d * L * 0.55 + Vector((0, 0, -0.002)), b + d * L + Vector((0, 0, -0.007))], [0.0050, 0.0036, 0.0006], 'h_fleece', seg=4)


P = part('YanTack', group='Gear', wfn=horse_w)
# 鞍韉四邊露出的羊毛
for path in (line(0, 0, 1, 0, 44), line(0, 1, 1, 1, 44), line(0, 0, 0, 1, 26), line(1, 0, 1, 1, 26)):
    pts = [S_cloth(u, v) for u, v in path]
    fleece(P, [q + out_of(q) * 0.004 for q in pts], [out_of(q) for q in pts], 0.0150)

# 鞍兩側的皮障泥, 上面兩條繫肚帶的皮條
for s in (1, -1):
    def S_flap(u, v, s=s):
        vv = 0.47 + (v - 0.5) * 0.56 * (1 - 0.30 * u ** 3)
        uu = (0.775 + 0.200 * u) if s > 0 else (0.225 - 0.200 * u)
        q = S_cloth(uu, vv)
        return q + out_of(q) * (0.011 + 0.004 * sin(pi * v))
    sheet(P, S_flap, 14, 22, 'saddle_l', thick=-0.006 * s)
    rim = [S_flap(k / 14, 0.0) for k in range(15)] + [S_flap(1.0, k / 22) for k in range(1, 23)] + [S_flap(1 - k / 14, 1.0) for k in range(1, 15)]
    tube(P, [q + out_of(q) * 0.002 for q in rim], 0.0055, 'h_leather', seg=6)
    for v_ in (0.34, 0.66):
        pts = [S_flap(0.10 + 0.86 * k / 10, v_) for k in range(11)]
        ribbon(P, [q + out_of(q) * 0.003 for q in pts], [out_of(q) for q in pts], 0.024, 0.004, 'h_leather')
        buckle(P, pts[6] + out_of(pts[6]) * 0.001, out_of(pts[6]), Z_)
    for u_, v_ in ((0.10, 0.10), (0.10, 0.90), (0.86, 0.16), (0.86, 0.84)):
        q = S_flap(u_, v_)
        stud(P, q + out_of(q) * 0.002, out_of(q), Y_, 0.0060, 'bronze')

# 攀胸: 銅泡之間加方銅牌, 每枚銅泡下掛一個銅鈴
for i in (11, 19, 29, 37):
    c, n = br[0][i], br[1][i]
    box(P, (0, 0, 0), (0.044, 0.028, 0.007), 'bronze', M=frame(c + n * 0.004, n, br[0][i + 1] - br[0][i - 1]))
for i in (7, 15, 24, 33, 41):
    c, n = br[0][i], br[1][i]
    k = 1.25 if i == 24 else 1.0
    top = c + n * 0.014 + Vector((0, 0, -0.034))
    tube(P, [c + n * 0.008 + Vector((0, 0, -0.016)), top + Vector((0, 0, 0.004))], 0.0028, 'h_leather', seg=5)
    MB = frame(top, -Z_)
    loft(P, [(0, 0, 0.000, 0.0050 * k, 0.0050 * k), (0, 0, 0.006 * k, 0.0125 * k, 0.0125 * k), (0, 0, 0.022 * k, 0.0165 * k, 0.0165 * k),
             (0, 0, 0.036 * k, 0.0185 * k, 0.0185 * k), (0, 0, 0.042 * k, 0.0215 * k, 0.0215 * k)], 'bronze', seg=12, caps=(True, False), M=MB)
    sphere(P, top + Vector((0, 0, -0.040 * k)), 0.0062 * k, 'bronze', seg=8, rings=5)
# 鞧帶與尻帶: 方銅牌; 臀側各垂兩枚雲形飾
for i in (5, 11, 17, 31, 37, 43):
    c, n = bc[0][i], bc[1][i]
    box(P, (0, 0, 0), (0.050, 0.030, 0.007), 'bronze', M=frame(c + n * 0.004, n, bc[0][i + 1] - bc[0][i - 1]))
for i in (8, 14, 34, 40):
    c, n = bc[0][i], bc[1][i]
    tube(P, [c + n * 0.006 + Vector((0, 0, -0.018)), c + n * 0.008 + Vector((0, 0, -0.046))], 0.0026, 'h_leather', seg=5)
    MP = frame(c + n * 0.008 + Vector((0, 0, -0.064)), n, Z_)
    for x_, y_, r_ in ((0.014, 0, 0.0145), (-0.006, 0.011, 0.0115), (-0.006, -0.011, 0.0115), (-0.022, 0, 0.0085)):
        loft(P, [(x_, y_, 0, r_, r_), (x_, y_, 0.004, r_ * 0.9, r_ * 0.9), (x_, y_, 0.006, r_ * 0.4, r_ * 0.4)], 'bronze', seg=10, M=MP)
for i in (9, 27):
    box(P, (0, 0, 0), (0.040, 0.026, 0.007), 'bronze', M=frame(hp_[0][i] + hp_[1][i] * 0.004, hp_[1][i], hp_[0][i + 1] - hp_[0][i - 1]))
# 轡頭的銅泡
for i in (4, 8, 12, 28, 32, 36):
    stud(P, nb[0][i] + nb[1][i] * 0.003, nb[1][i], HD, 0.0048, 'bronze')
for i in (3, 6, 14, 17):
    stud(P, bb[0][i] + bb[1][i] * 0.003, bb[1][i], HD, 0.0048, 'bronze')
# 束尾的皮條垂下兩截
_t = 0.560
_c = Vector((0, D.y + 0.015 + 0.135 * sin(min(1.0, _t * 2.4) * pi / 2) - 0.02 * _t * _t, D.z - 0.02 - (D.z - 0.40) * _t))
PT = part('YanTailTie', group='Gear', wfn=tail_w)
for sx in (1, -1):
    ribbon(PT, [_c + Vector((sx * 0.050, 0.075, 0.0)), _c + Vector((sx * 0.064, 0.090, -0.060)), _c + Vector((sx * 0.060, 0.094, -0.135))],
           [Vector((sx * 0.5, 1, 0)).normalized()] * 3, 0.018, 0.004, 'hb_rim')

# --- 行囊 ---
P = part('YanPack', 'body', 'Gear')
RY = 0.218
RZ = surf((0, RY, 1.08), [Z_])[0][0].z + 0.070
roll = [Vector((x, RY + 0.004 * sin(x * 9), RZ - 0.030 * (abs(x) / 0.25) ** 2)) for x in (-0.25, -0.17, -0.08, 0.0, 0.08, 0.17, 0.25)]
tube(P, roll, [0.060, 0.063, 0.064, 0.064, 0.064, 0.063, 0.060], 'felt', seg=18, caps=True)
for sx in (1, -1):                                                                                  # 兩端看得到捲起的螺旋
    c = roll[-1 if sx > 0 else 0] + Vector((sx * 0.003, 0, 0))
    tube(P, [c + Vector((0, (0.056 - 0.046 * t) * cos(t * 6.5 * pi), (0.056 - 0.046 * t) * sin(t * 6.5 * pi))) for t in [k / 60 for k in range(61)]],
         0.0034, 'felt_d', seg=5)
    cx = sx * 0.115                                                                                  # 兩道捆帶, 往前繫到鞍後
    cz = RZ - 0.030 * (0.115 / 0.25) ** 2
    tube(P, [Vector((cx, RY + 0.0665 * cos(a), cz + 0.0665 * sin(a))) for a in [2 * pi * k / 24 for k in range(24)]], [(0.0030, 0.0120)] * 24,
         'h_leather', seg=6, closed=True, up=(1, 0, 0))
    box(P, (cx, RY - 0.050, cz + 0.046), (0.030, 0.022, 0.008), 'bronze', M=Rx(-42, 4).to_4x4() if False else None)
for s in (1, -1):                                                                                    # 鞍囊
    a, n = surf((0, 0.285, 1.020), [X_ * s], 0.0)
    a, n = a[0], n[0]
    MBg = frame(a + n * 0.004, n, Y_ * s)                                                           # local z = 往外, local y = 往上
    loft(P, [(0, -0.010, 0.000, 0.094, 0.080), (0, -0.010, 0.028, 0.108, 0.094), (0, -0.012, 0.066, 0.110, 0.096), (0, -0.012, 0.082, 0.098, 0.084)],
         'saddle_l', seg=28, n=4.5, M=MBg)
    loft(P, [(0, 0.038, 0.074, 0.114, 0.060), (0, 0.036, 0.090, 0.112, 0.058), (0, 0.036, 0.093, 0.104, 0.050)], 'h_leather', seg=28, n=4.0, M=MBg,
         caps=(False, True))                                                                         # 囊蓋
    box(P, (0, -0.020, 0.090), (0.028, 0.120, 0.006), 'h_leather', M=MBg)                            # 扣帶
    box(P, (0, -0.046, 0.094), (0.040, 0.034, 0.006), 'bronze', M=MBg)
    box(P, (0, -0.046, 0.0955), (0.022, 0.018, 0.006), 'h_leather', M=MBg)
    for x_ in (-0.070, 0.070):                                                                       # 吊帶: 往上搭過馬背
        st = [surf((0, 0.285 + x_ * s, z), [(X_ * s * cos(radians(t)) + Z_ * sin(radians(t)))], 0.007) for z, t in ((1.03, 20), (1.03, 38), (1.03, 56), (1.03, 74), (1.03, 90))]
        ribbon(P, [MBg @ Vector((x_, 0.060, 0.050))] + [q[0][0] for q in st], [n] + [q[1][0] for q in st], 0.026, 0.005, 'h_leather')

# --- 馬鐙 ---
TREAD_Z = SEAT.z - 0.590
for s, sfx in ((1, '.L'), (-1, '.R')):
    hang = S_seat(0.93 if s > 0 else 0.07, 0.40)
    hang = hang + out_of(hang) * 0.040
    tread = Vector((s * max(abs(hang.x) + 0.050, 0.368), hang.y + 0.010, TREAD_Z))
    bone('stirrup' + sfx, hang, tread, 'body')
    P = part('Stirrup' + sfx, 'stirrup' + sfx, 'Gear')
    ax = (hang - tread).normalized()
    MS = frame(tread, ax, Vector((s * 0.45, 1, 0)))                                                  # local z = 往掛點, local x = 鐙面的寬 (略為扭向前方)
    AH = 0.150                                                                                       # 鐙環的高
    arch = [(0.060 * cos(t) * (1 - 0.10 * sin(t)), 0, 0.004 + (AH - 0.004) * sin(t) ** 0.85) for t in [pi * k / 20 for k in range(21)]]
    tube(P, arch, [(0.0052, 0.0090)] * 21, 'bronze', seg=8, up=(0, 1, 0), M=MS)
    box(P, (0, 0, 0.002), (0.128, 0.044, 0.010), 'bronze', M=MS)                                     # 踏板
    box(P, (0, 0, AH + 0.010), (0.040, 0.012, 0.024), 'bronze', M=MS)                                # 穿鐙革的方孔
    L = (hang - tread).length
    ribbon(P, [MS @ Vector((0, 0, z)) for z in (AH + 0.012, AH + 0.5 * (L - AH), L)], [MS.to_3x3() @ Vector((0, 1, 0)) * 1.0] * 3, 0.026, 0.005, 'h_leather')
    box(P, (0, 0.004, AH + 0.45 * (L - AH)), (0.034, 0.008, 0.030), 'bronze', M=MS)


def shade_yan_horse():
    shade('h_fleece', var=0.38, nscale=150, bump=1.5, bscale=1700, rvar=0.02, dirt=0.25, ao=0.60)
    shade('felt', var=0.24, nscale=30, bump=1.0, bscale=1100, rvar=0.03, dirt=0.35, ao=0.65, weave=160)
    shade('felt_d', var=0.20, nscale=30, bump=0.8, bscale=1100, rvar=0.03, ao=0.6)
