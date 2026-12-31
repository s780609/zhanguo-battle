# 騎乘用戰馬的鞍具, 以及披甲戰馬的馬甲 —— 由 build_horse.py 在 UNIT=armored / UNIT=riding 時 exec (共用它的 surf / ring / strap / hp 等工具與馬身)
# 部件 (兩種都有): Saddle (鞍與鞍韉) / Tack (轡頭、肚帶) / Reins (韁繩) / WrapTail (束尾)
#   UNIT=armored 另有: Chamfron (面簾, head 骨) / Crinet (頸甲, 隨頸蒙皮) / Peytral (當胸, 半硬) / Crupper (搭後, 半硬)
#   UNIT=riding  另有: Tack 裡多了攀胸 (綴銅泡)、胸下的帶、頸帶、鞧帶、尻帶與垂飾
mat('hb1', (0.040, 0.017, 0.014), 0.46)          # 馬甲片: 和步卒同色的髹漆皮
mat('hb2', (0.031, 0.014, 0.012), 0.50)
mat('hb3', (0.052, 0.021, 0.016), 0.44)
mat('hb_lace', (0.260, 0.028, 0.022), 0.80)
mat('hb_rim', (0.110, 0.055, 0.028), 0.60)       # 甲緣的寬皮邊
mat('cham_l', (0.060, 0.032, 0.022), 0.50)       # 面簾 (整片厚皮)
mat('saddle_l', (0.150, 0.080, 0.040), 0.58)     # 鞍
HLAM = dict(cords=True, mats=['hb1', 'hb1', 'hb2', 'hb3'], th=0.0036, wf=0.585, hf=0.62, cord_mat='hb_lace', cord_w=0.0022)


def grid_surface(rows):
    """rows[i][j] (i 沿 v, j 沿 u) 的雙線性內插曲面 S(u, v)"""
    nv, nu = len(rows), len(rows[0])

    def S(u, v):
        fu, fv = min(max(u, 0.0), 1.0) * (nu - 1), min(max(v, 0.0), 1.0) * (nv - 1)
        j, i = min(int(fu), nu - 2), min(int(fv), nv - 2)
        b, a = fu - j, fv - i
        return rows[i][j] * (1 - a) * (1 - b) + rows[i + 1][j] * a * (1 - b) + rows[i][j + 1] * (1 - a) * b + rows[i + 1][j + 1] * a * b
    return S


def smooth_rows(rows, it=2):
    """馬甲是硬的, 不會跟著每一塊肌肉起伏: 把投影出來的格點磨順"""
    for _ in range(it):
        new = [[q.copy() for q in r] for r in rows]
        for i in range(len(rows)):
            for j in range(len(rows[0])):
                acc, n = Vector((0, 0, 0)), 0
                ei, ej = i in (0, len(rows) - 1), j in (0, len(rows[0]) - 1)
                if ei and ej:
                    continue                                               # 四角不動; 邊上的點只沿著邊磨, 免得整片縮小
                for di, dj in ((0, 0), (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
                    if (ei and di) or (ej and dj):
                        continue
                    acc += rows[i + di][j + dj]
                    n += 1
                new[i][j] = acc / n
        rows = new
    return rows


def edging(P, S, inside, path, width=0.030, lift=0.006, studs=5, mat_name='hb_rim'):
    pts = [S(u, v) for u, v in path]
    nr = [(q - inside(q)).normalized() for q in pts]
    pts = [q + n * lift for q, n in zip(pts, nr)]
    bound_strap(P, pts, nr, width, 0.006, mat_name)
    for k in range(studs):
        i = int((k + 0.5) / studs * (len(pts) - 1))
        stud(P, pts[i] + nr[i] * 0.0035, nr[i], Vector((0, 0, 1)), 0.0058, 'bronze')


def line(u0, v0, u1, v1, n=24):
    return [(u0 + (u1 - u0) * k / n, v0 + (v1 - v0) * k / n) for k in range(n + 1)]


if ARMORED:                                      # 馬甲只有披甲戰馬才有; 鞍具兩種馬共用
    # ----------------------------------------------------------------------------
    # 頸甲: 由耳後到肩前, 蓋住頸脊與兩側
    # ----------------------------------------------------------------------------
    NLEN = (J['poll'] - J['neck0']).length
    rows = []
    for i in range(13):
        t = 0.93 - 0.76 * i / 12
        half = 108 - 30 * (i / 12) ** 1.6
        q, _ = ring(NECK_B + NECK_D * (NLEN * t), NECK_UP, X_, -half, half, 33, 0.013)
        rows.append(q)
    S_cr = grid_surface(smooth_rows(rows, 1))


    def in_neck(c):
        return NECK_B + NECK_D * (c - NECK_B).dot(NECK_D)


    P = part('Crinet', group='Gear', wfn=horse_w)
    sheet(P, lambda u, v: S_cr(u, v) - (S_cr(u, v) - in_neck(S_cr(u, v))).normalized() * 0.004, 32, 24, 'lacing', thick=0.002)
    lamellar(P, S_cr, 0, 1, 14, 0, 1, 9, in_neck, **HLAM)
    for path in (line(0, 0, 1, 0), line(0, 1, 1, 1), line(0, 0, 0, 1), line(1, 0, 1, 1)):
        edging(P, S_cr, in_neck, path, 0.026, studs=4)

    # ----------------------------------------------------------------------------
    # 當胸: 圍住前胸與兩肩, 下緣垂到前臂上段
    # ----------------------------------------------------------------------------
    PC = Vector((0, -0.42, 0))
    NPH, PHI = 37, 127.0
    rows = [[] for _ in range(14)]
    for j in range(NPH):
        ph = radians(-PHI + 2 * PHI * j / (NPH - 1))
        d = Vector((sin(ph), -cos(ph), 0))
        ztop = 1.170 + 0.075 * (abs(ph) / radians(PHI)) ** 1.2
        hold = None
        for i in range(14):
            z = ztop + (0.745 - ztop) * i / 13
            if z >= 0.930:
                hold = surf(PC + Vector((0, 0, z)), [d], 0.018)[0][0]
                q = hold
            else:                                                              # 胸下懸空的部分: 直直垂下, 略往外張
                base = surf(PC + Vector((0, 0, 0.930)), [d], 0.018)[0][0] if hold is None or hold.z > 0.96 else hold
                q = Vector((base.x, base.y, z)) + d * (0.035 * (0.930 - z) / 0.2)
            rows[i].append(q)
    S_pe = grid_surface(smooth_rows(rows))


    def in_chest(c):
        return Vector((0, -0.42, c.z))


    def peytral_w(co):
        """當胸掛在胸前和兩肩上: 前胸中央跟著 chest, 兩側的垂片越往下越跟著同側的上臂 (f_upper) 擺"""
        k = 0.50 * sstep(1.12, 0.80, co.z) * sstep(0.10, 0.22, abs(co.x))
        return {'chest': 1 - k, 'f_upper' + ('.L' if co.x >= 0 else '.R'): k}


    P = part('Peytral', 'chest', 'Gear')
    P.soft = peytral_w
    sheet(P, lambda u, v: S_pe(u, v) - (S_pe(u, v) - in_chest(S_pe(u, v))).normalized() * 0.004, 36, 22, 'lacing', thick=0.002)
    lamellar(P, S_pe, 0, 1, 22, 0, 1, 9, in_chest, **HLAM)
    for path in (line(0, 0, 1, 0, 36), line(0, 1, 1, 1, 36), line(0, 0, 0, 1), line(1, 0, 1, 1)):
        edging(P, S_pe, in_chest, path, 0.034, studs=7 if len(path) > 30 else 4)
    ws = ring((0, -0.300, 1.10), Z_, X_, -62, 62, 33, 0.012)                                          # 當胸後上角跨過鬐甲的吊帶
    ws = ([S_pe(0, 0.02) + X_ * -0.012] + ws[0] + [S_pe(1, 0.02) + X_ * 0.012], [-X_] + ws[1] + [X_])
    strap(P, ws, 0.034, 'hb_rim')

    # ----------------------------------------------------------------------------
    # 搭後: 蓋住腰臀, 兩側垂到股上, 尾根處留缺口
    # ----------------------------------------------------------------------------
    NTH = 29
    rows = []
    for i in range(13):
        y = 0.250 + 0.415 * i / 12
        q, _ = ring((0, y, 1.02), Z_, X_, -100, 100, NTH, 0.018)
        lo_l, lo_r = q[0], q[-1]
        hang_l = [Vector((lo_l.x - 0.010 * k, lo_l.y, lo_l.z - 0.085 * k)) for k in (3, 2, 1)]
        hang_r = [Vector((lo_r.x + 0.010 * k, lo_r.y, lo_r.z - 0.085 * k)) for k in (1, 2, 3)]
        rows.append(hang_l + q + hang_r)
    S_cu = grid_surface(smooth_rows(rows))


    def in_hind(c):
        return Vector((0, c.y, 1.0))


    def crupper_w(co):
        """搭後蓋在腰臀上: 臀頂跟著 hind, 兩側的垂片越往下越跟著同側的股 (h_thigh) 擺"""
        k = 0.50 * sstep(1.15, 0.78, co.z) * sstep(0.12, 0.24, abs(co.x))
        return {'hind': 1 - k, 'h_thigh' + ('.L' if co.x >= 0 else '.R'): k}


    P = part('Crupper', 'hind', 'Gear')
    P.soft = crupper_w
    sheet(P, lambda u, v: S_cu(u, v) - (S_cu(u, v) - in_hind(S_cu(u, v))).normalized() * 0.004, 36, 24, 'lacing', thick=0.002)
    lamellar(P, S_cu, 0, 1, 24, 0, 1, 8, in_hind, **HLAM)
    for path in (line(0, 0, 1, 0, 36), line(0, 1, 1, 1, 36), line(0, 0, 0, 1), line(1, 0, 1, 1)):
        edging(P, S_cu, in_hind, path, 0.034, studs=7 if len(path) > 30 else 4)
    bc = ring((0, 0.44, 0.985), Y_, X_, -80, 80, 41, 0.010)                                           # 鞧帶: 由搭後兩側繞過臀後、尾下
    strap(P, bc, 0.040, 'hb_rim')

    # ----------------------------------------------------------------------------
    # 面簾: 整片厚皮由額頂蓋到鼻樑, 眼部兩側挖開, 額上一枚銅泡
    # ----------------------------------------------------------------------------
    CH_A = [(0.030, 52), (0.070, 62), (0.100, 92), (0.126, 52), (0.205, 50), (0.250, 80), (0.330, 76), (0.405, 60)]
    rows = []
    for i in range(20):
        s_ = 0.030 + 0.375 * i / 19
        a = lerp_tab(CH_A, s_)[0]
        q, _ = ring(hp(s_, 0.010), HF, X_, -a, a, 21, 0.0075)
        rows.append(q)
    S_ch = grid_surface(rows)


    def in_head(c):
        s_ = (c - hp(0.0, 0.010)).dot(HD)
        return hp(0.0, 0.010) + HD * s_


    P = part('Chamfron', 'head', 'Gear')
    sheet(P, S_ch, 40, 57, 'cham_l', thick=-0.004)
    for path in (line(0, 0, 0, 1, 57), line(1, 0, 1, 1, 57), line(0, 0, 1, 0, 14), line(0, 1, 1, 1, 14)):
        pts = [S_ch(u, v) for u, v in path]
        tube(P, pts, 0.0048, 'hb_rim', seg=6)
    for vv in (0.10, 0.62, 0.90):
        for uu in (0.06, 0.94):
            q = S_ch(uu, vv)
            n = (q - in_head(q)).normalized()
            stud(P, q + n * 0.001, n, HD, 0.0052, 'bronze')
    fr2 = S_ch(0.5, 0.30)
    MF2 = frame(fr2 + HF * 0.001, (fr2 - in_head(fr2)).normalized())
    loft(P, [(0, 0, 0, 0.040, 0.040), (0, 0, 0.005, 0.038, 0.038), (0, 0, 0.012, 0.024, 0.024), (0, 0, 0.017, 0.009, 0.009), (0, 0, 0.018, 0.002, 0.002)],
         'bronze', seg=18, M=MF2)
    ridge = [S_ch(0.5, 0.40 + 0.58 * k / 12) for k in range(13)]                                      # 鼻樑上的中脊
    tube(P, [q + (q - in_head(q)).normalized() * 0.002 for q in ridge], [(0.0030, 0.0085)] * 13, 'hb_rim', seg=6, up=tuple(HF))

# ----------------------------------------------------------------------------
# 鞍韉 (垂在兩側的墊布) 與鞍 (前後有鞍橋)
# ----------------------------------------------------------------------------
NYs, NAs = 15, 31
grid = []
for y in [-0.270 + 0.47 * i / (NYs - 1) for i in range(NYs)]:
    q, _ = ring((0, y, 1.08), Z_, X_, -84, 84, NAs - 4, 0.013)
    lo_l, lo_r = q[0], q[-1]
    grid.append([Vector((lo_l.x - 0.006 * k, lo_l.y, lo_l.z - 0.080 * k)) for k in (2, 1)] + q
                + [Vector((lo_r.x + 0.006 * k, lo_r.y, lo_r.z - 0.080 * k)) for k in (1, 2)])
S_cloth = grid_surface(smooth_rows(grid, 1))                # u 繞馬背 (0 = 馬的右下緣... 1 = 左下緣), v 由前往後


def in_back(c):
    return Vector((0, c.y, 1.08))


def cloth_hem(q, n, o):
    """貼身的地方直接折進馬身; 兩側懸空垂下的地方往布底下收 3 公分, 由下往上看才有厚度"""
    g = float(H.horse(*[np.array([c], dtype=np.float32) for c in q])[0])
    t = sstep(0.018, 0.035, g)
    return [q + o * 0.0035 - n * 0.0005, q + o * 0.006 - n * 0.004, q + o * (0.006 - 0.036 * t) - n * ((g + 0.008) * (1 - t) + 0.008 * t)]


# 鞍韉自成一件 (SaddlePad): 和鞍綁在一起減面時, 額度會被皮鞍和鑲邊搶光, 遠看整塊布都不見
CLOTH = [[(q, (q - in_back(q)).normalized()) for q in (S_cloth(j / 34, i / 28) for j in range(35))] for i in range(29)]
P = part('SaddlePad', group='Gear', wfn=horse_w)
felt(P, CLOTH, cloth_hem)
P = part('Saddle', group='Gear', wfn=horse_w)
for path in (line(0, 0, 1, 0, 40), line(0, 1, 1, 1, 40), line(0, 0, 0, 1), line(1, 0, 1, 1)):
    edging(P, S_cloth, in_back, path, 0.022, lift=0.003, studs=0)


def S_seat(u, v):
    """鞍: 鞍韉中段往上墊高, 前後各有一道拱起的鞍橋"""
    uu = 0.20 + 0.60 * u
    vv = 0.07 + 0.78 * v
    q = S_cloth(uu, vv)
    top = cos(pi * (u - 0.5)) ** 2                                         # 1 = 馬背正上方, 0 = 鞍翼下緣
    h = 0.012 + 0.018 * top + (0.050 * math.exp(-((v - 0.04) / 0.11) ** 2) + 0.074 * math.exp(-((v - 0.98) / 0.13) ** 2)) * top ** 1.3
    if YAN:                                                                # 高橋鞍: 前後鞍橋更高更陡
        h = 0.012 + 0.018 * top + (0.082 * math.exp(-((v - 0.03) / 0.085) ** 2) + 0.092 * math.exp(-((v - 0.99) / 0.100) ** 2)) * top ** 1.3 * math.exp(-((u - 0.5) / 0.27) ** 4)
    return q + (q - in_back(q)).normalized() * h


sheet(P, S_seat, 36, 34, 'saddle_l', thick=-0.008)
rimpts = [S_seat(k / 36, 0.0) for k in range(37)] + [S_seat(1.0, k / 30) for k in range(1, 31)] + [S_seat(1 - k / 36, 1.0) for k in range(1, 37)] \
    + [S_seat(0.0, 1 - k / 30) for k in range(1, 30)]
tube(P, [q + (q - in_back(q)).normalized() * 0.001 for q in rimpts], 0.0060, 'h_leather', seg=6, closed=True)
for uu in (0.10, 0.90):
    for vv in (0.20, 0.80):
        q = S_seat(uu, vv)
        stud(P, q + (q - in_back(q)).normalized() * 0.002, (q - in_back(q)).normalized(), Y_, 0.0065, 'bronze')
SEAT = S_seat(0.5, 0.50)
bone('saddle', SEAT, SEAT + Vector((0, -0.20, 0)), 'body')                 # 騎者的坐點: 騎兵骨架的原點放在這裡

P = part('Tack', group='Gear', wfn=horse_w)
g = ring((0, -0.085, 1.10), X_, Z_, 0, 360, 73, 0.024)                                           # 肚帶
strap(P, (g[0][:-1], g[1][:-1]), 0.055, closed=True)
buckle(P, g[0][66] - g[1][66] * 0.004, g[1][66], Z_)
buckle(P, g[0][42] - g[1][42] * 0.004, g[1][42], Z_)


def phalera(P, c, n, r=0.027):
    """綴在皮帶上的銅泡 (圓形、中央隆起)"""
    M = frame(Vector(c) + Vector(n) * 0.005, n)
    loft(P, [(0, 0, 0, r, r), (0, 0, 0.005, r * 0.94, r * 0.94), (0, 0, 0.0075, r * 0.62, r * 0.62), (0, 0, 0.0125, r * 0.40, r * 0.40),
             (0, 0, 0.0150, r * 0.12, r * 0.12)], 'bronze', seg=16, M=M)


if RIDING:
    # 攀胸: 由鞍前兩側繞過前胸, 綴五枚銅泡; 中央一條帶子穿過兩前肢之間接到肚帶
    BRC = Vector((0, -0.455, 1.055))
    e1 = Vector((0, -cos(radians(15)), -sin(radians(15))))
    br = ring(BRC, e1, X_, -90, 90, 49)
    strap(P, br, 0.046)
    for i in (7, 15, 24, 33, 41):
        phalera(P, br[0][i], br[1][i], 0.030 if i == 24 else 0.024)
    bl = [surf((0, y, 0.95), [-Z_], 0.006) for y in (-0.64, -0.56, -0.48, -0.40, -0.32, -0.24, -0.16, -0.090)]
    strap(P, ([br[0][24]] + [q[0][0] for q in bl], [br[1][24]] + [q[1][0] for q in bl]), 0.030)
    nk = ring(BRC, (Vector((0, -0.335, 1.43)) - BRC).normalized(), X_, -90, 90, 41)                   # 頸帶: 跨過鬐甲前, 把攀胸吊住
    strap(P, nk, 0.030)
    # 鞧帶: 繞過臀後; 尻帶跨過臀上; 兩者在臀側的銅泡會合, 往前接到鞍後, 往下垂一條飾帶
    bc = ring((0, 0.44, 0.985), Y_, X_, -90, 90, 49)
    strap(P, bc, 0.042)
    hp_ = ring((0, 0.44, 0.985), Z_, X_, -90, 90, 37)
    strap(P, hp_, 0.032)
    for s in (1, -1):
        fs = [surf((0, y, 1.055 + 0.050 * (1 - sstep(-0.455, -0.24, y))), [X_ * s], 0.006) for y in (-0.455, -0.40, -0.35, -0.30, -0.25, -0.20)]
        strap(P, ([q[0][0] for q in fs], [q[1][0] for q in fs]), 0.040)                               # 攀胸 -> 鞍前
        rs = [surf((0, y, 0.985 + 0.105 * sstep(0.44, 0.14, y)), [X_ * s], 0.006) for y in (0.44, 0.39, 0.34, 0.29, 0.24, 0.19, 0.14)]
        strap(P, ([q[0][0] for q in rs], [q[1][0] for q in rs]), 0.038)                               # 鞧帶 -> 鞍後
        buckle(P, rs[3][0][0], rs[3][1][0], Y_)
        phalera(P, rs[0][0][0], rs[0][1][0], 0.028)
        phalera(P, fs[0][0][0], fs[0][1][0], 0.026)
        for dy, ln in ((-0.030, 0.115), (0.030, 0.095)):                                              # 垂飾: 兩條短皮帶, 帶尾包銅
            pd = [surf((0, 0.44 + dy, 0.985 - ln * k / 4), [X_ * s], 0.007) for k in range(5)]
            strap(P, ([q[0][0] for q in pd], [q[1][0] for q in pd]), 0.020)
            box(P, (0, 0, 0), (0.024, 0.030, 0.008), 'bronze', M=frame(pd[-1][0][0] + pd[-1][1][0] * 0.002, pd[-1][1][0], Z_))

# 韁繩: 兩側銜環 -> 沿頸側往後 -> 搭在鞍前橋前的鬐甲上。末端跟著 rein 骨: 有騎者時把這根骨頭移到他執韁的左手 (RIDER_HAND, 相對 saddle 骨)
REIN_HOLD = S_seat(0.5, 0.0) + Vector((0, -0.045, 0.030))
RIDER_HAND = Vector((0.123, -0.349, 0.277))
bone('rein', REIN_HOLD, REIN_HOLD + Vector((0, -0.10, 0)), 'body')


def rein2_w(co):
    t = sstep(BIT[1].y, REIN_HOLD.y, co.y)
    return {'head': 1 - t, 'rein': t}


P = part('Reins', group='Gear', wfn=rein2_w)
for s in (1, -1):
    a = BIT[s] + X_ * (s * 0.014)
    mid = Vector((s * 0.235, -0.560, 1.250))
    pts = []
    for i in range(21):
        t = i / 20
        q = (1 - t) ** 2 * a + 2 * t * (1 - t) * mid + t ** 2 * REIN_HOLD
        q.x = s * max(abs(q.x), 0.004)
        pts.append(q)
    tube(P, pts, [(0.0030, 0.0075)] * 21, 'h_leather', seg=4, up=(0, 0, 1))

# 束尾: 尾巴中段用皮條一圈圈紮起 (披甲戰馬七圈; 騎乘戰馬只在偏下處紮三圈)
P = part('WrapTail', group='Gear', wfn=tail_w)
for k in range(3 if RIDING else 7):
    t = (0.520 + 0.024 * k) if RIDING else (0.385 + 0.022 * k)
    c = Vector((0, D.y + 0.015 + 0.135 * sin(min(1.0, t * 2.4) * pi / 2) - 0.02 * t * t, D.z - 0.02 - (D.z - 0.40) * t))
    rx = 0.024 + 0.060 * sin(pi * min(1.0, t * 1.2)) * (0.6 + 0.4 * t) + 0.012
    ry = 0.022 + 0.052 * t + 0.012
    tube(P, [c + Vector((rx * cos(a_), ry * sin(a_), 0.004 * sin(2 * a_ + k))) for a_ in [2 * pi * q / 20 for q in range(20)]],
         [(0.0050, 0.0115)] * 20, 'hb_rim', seg=6, closed=True, up=(0, 0, 1))


def shade_barding():
    for n in ('hb1', 'hb2', 'hb3'):
        shade(n, var=0.30, nscale=70, bump=0.35, bscale=380, rvar=0.18, bevel=0.0012, island=0.14, dirt=0.40, ao=0.80,
              edge=((0.13, 0.07, 0.05), 0.4), coat=0.25)
    shade('hb_lace', var=0.22, nscale=60, bump=0.6, bscale=900, rvar=0.05, dirt=0.35, ao=0.5)
    shade('hb_rim', var=0.32, nscale=40, bump=0.45, bscale=320, rvar=0.18, bevel=0.0012, ao=0.7, edge=((0.28, 0.16, 0.09), 0.5))
    shade('cham_l', var=0.30, nscale=26, bump=0.45, bscale=300, rvar=0.18, bevel=0.0015, dirt=0.30, ao=0.7, edge=((0.20, 0.12, 0.08), 0.5))
    shade('saddle_l', var=0.30, nscale=24, bump=0.45, bscale=300, rvar=0.18, bevel=0.0015, dirt=0.30, ao=0.7, edge=((0.34, 0.20, 0.11), 0.5))
