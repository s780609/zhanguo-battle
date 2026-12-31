# 齊國技擊的零件 —— 由 build_bu_zu.py 以 exec 載入 (接在趙國零件之後, 用自己的亂數, 不影響前面零件的形狀)
#   身體、甲、冑、披膊、箭箙、行縢、草鞋都沿用灰綠袍系列; 袍褲用換色版 (core.PALETTES['qi']): 絳紅的袍、藍灰的領與下襬、玄色的褲
#   JijiPlume  盔頂的銅管與三根雉尾      JijiPouch  右前腰的皮囊      JijiBow  背在背後的弓 (綁在 quiver 骨)
#   Ji_Cross   十字戟 (矛頭 + 橫出的戈援與內), 掛在 prop.R
QR = random.Random(131)
mat('qi_robe', (0.215, 0.030, 0.030), 0.95)       # 絳紅麻袍
mat('qi_trim', (0.062, 0.082, 0.135), 0.95)       # 藍灰的領與下襬
mat('qi_trous', (0.036, 0.027, 0.038), 0.94)      # 玄色的褲
mat('feather', (0.330, 0.185, 0.075), 0.80)       # 雉尾: 赭褐帶深色橫斑
mat('quill', (0.560, 0.470, 0.320), 0.55)         # 羽軸
QI_REMAP = {'robe': 'qi_robe', 'robe_sk': 'qi_robe', 'robe_alt': 'qi_robe', 'robe_col': 'qi_trim', 'robe_hem': 'qi_trim', 'trous': 'qi_trous'}

# --- 盔頂的羽 ---
P = part('JijiPlume', 'head', 'Gear')
loft(P, [(0, HY, 1.781, 0.0078, 0.0078), (0, HY + 0.002, 1.790, 0.0086, 0.0086), (0, HY + 0.006, 1.806, 0.0094, 0.0094),
         (0, HY + 0.007, 1.810, 0.0102, 0.0102), (0, HY + 0.008, 1.813, 0.0090, 0.0090)], 'bronze', seg=10, M=HM)       # 插羽的銅管


def feather(P, base, d0, bend, length, width, face, n=20, mats=('feather', 'quill')):
    """一根羽毛: 羽片是一條兩頭尖的薄帶, 中間一根羽軸; face = 羽片朝哪一面 (世界方向)"""
    pts, q, d = [], Vector(base), Vector(d0).normalized()
    for i in range(n + 1):
        pts.append(q.copy())
        d = (d + Vector(bend) * (1.5 / n) * (0.25 + 1.5 * i / n)).normalized()
        q = q + d * (length / n)
    vane, rach = [], []
    for i in range(n + 1):
        t = i / n
        w = width * min(1.0, (t / 0.16) ** 0.7) * (1 - 0.55 * t ** 2.2) * (1 + 0.10 * sin(t * 37 + width * 900)) if t > 0.03 else 0.0018
        vane.append((0.0007, max(w * min(1.0, (1 - t) / 0.06) ** 0.6, 0.0012)))
        rach.append(0.0016 * (1 - 0.75 * t))
    nr = [Vector(face)] * (n + 1)
    tube(P, pts, vane, mats[0], seg=6, normals=nr, smooth=False)
    tube(P, [p_ + Vector(face) * 0.0004 for p_ in pts[:-1]], rach[:-1], mats[1], seg=5)


F0 = HM @ Vector((0, HY + 0.007, 1.808))
for dx, dy, ln, wd, bx in ((0.00, 0.30, 0.300, 0.0165, 0.00), (-0.22, 0.42, 0.265, 0.0150, -0.10), (0.24, 0.50, 0.240, 0.0140, 0.12),
                           (-0.06, 0.75, 0.150, 0.0125, -0.05), (0.10, 0.10, 0.130, 0.0110, 0.06)):
    d0 = Vector((dx, dy, 1.0)).normalized()
    side = Vector((1, 0, 0)) - d0 * d0.x
    feather(P, F0 + d0 * 0.002, d0, (bx, 1.0, -0.38), ln, wd, (side.cross(d0)).normalized() * -1 + Vector((QR.uniform(-0.25, 0.25), 0, 0)))

# --- 右前腰的皮囊 ---
P = part('JijiPouch', 'hips', 'Gear')
_a = radians(-131)
_c = Vector((*se(_a, 0.2075, 0.1660, NT), 0.940))
_n = Vector((cos(_a), sin(_a) * 0.2075 / 0.1660, 0)).normalized()
MP = Matrix((Vector((0, 0, 1)).cross(_n), _n, Vector((0, 0, 1)))).transposed().to_4x4()
MP.translation = _c
loft(P, [(0, 0.012, -0.046, 0.026, 0.008), (0, 0.016, -0.038, 0.034, 0.015), (0, 0.019, 0.000, 0.038, 0.019), (0, 0.018, 0.034, 0.037, 0.017),
         (0, 0.014, 0.043, 0.032, 0.011)], 'leather', seg=20, n=3.2, M=MP)                             # 囊身
loft(P, [(0, 0.019, 0.046, 0.0335, 0.0125), (0, 0.0215, 0.036, 0.0395, 0.0190), (0, 0.0225, 0.006, 0.0405, 0.0205),
         (0, 0.0235, -0.012, 0.0330, 0.0200), (0, 0.0240, -0.021, 0.0180, 0.0195)], 'leather_dark', seg=20, n=3.2, M=MP,
     caps=(True, False), a0=radians(18), a1=radians(162))                                             # 掀蓋 (只蓋住外側)
stud(P, MP @ Vector((0, 0.044, -0.014)), MP.to_3x3() @ Vector((0, 1, 0)), Vector((0, 0, 1)), 0.0048, 'bronze')
_lp = [MP @ Vector((0.038 * cos(t), 0.0215 + 0.0212 * sin(t), 0.004)) for t in [radians(18 + 144 * k / 16) for k in range(17)]]
stitch_line(P, _lp, [MP.to_3x3() @ Vector((0, 1, 0))] * 17, lift=0.0006)
for sx in (-0.020, 0.020):                                                                            # 兩條穿過腰帶的皮襻
    tube(P, [MP @ Vector((sx, 0.004, 0.036)), MP @ Vector((sx, -0.002, 0.060)), MP @ Vector((sx, -0.004, 0.092))],
         [(0.0020, 0.0075)] * 3, 'leather_dark', seg=6, normals=[MP.to_3x3() @ Vector((0, 1, 0))] * 3)

# --- 背在背後的弓: 貼著背、略斜, 上梢在右肩後, 下梢在左臀後, 整張弓都在身體輪廓之內 ---
P = part('JijiBow', 'quiver', 'Gear')                                                                 # 綁在 quiver 骨 (chest 的子骨), 跟著上身動
_bz = Vector((-0.30, 0.0, 0.954)).normalized()
MBW = frame(Vector((0.0, 0.218, 1.26)), _bz, (0.10, 1.0, 0.0))
bow(P, MBW, length=1.18)
for dz in (-0.10, 0.10):                                                                              # 把弓繫在背帶上的兩道皮繩
    c_ = MBW.translation + _bz * dz
    tube(P, [c_ + Vector((0.0, -0.066, 0.0)), c_ + Vector((0.017, -0.020, 0.0)), c_ + Vector((0.015, 0.017, 0.0)), c_ + Vector((-0.015, 0.017, 0.0)),
             c_ + Vector((-0.017, -0.020, 0.0)), c_ + Vector((0.0, -0.066, 0.0))], 0.0026, 'leather_dark', seg=5)

# --- 十字戟 ---
P = part('Ji_Cross', 'prop.R', 'Weapons')
XTOP = 2.00 - POLE_BUTT
pole(P, MR, POLE_BUTT, XTOP, bands=(XTOP - 0.30, XTOP - 0.36, XTOP - 0.95, XTOP - 1.60))
loft(P, [(0, 0, XTOP - 0.170, SR + 0.0005, SR + 0.0005), (0, 0, XTOP - 0.165, SR + 0.0034, SR + 0.0034), (0, 0, XTOP - 0.010, SR + 0.0028, SR + 0.0028),
         (0, 0, XTOP + 0.045, 0.0110, 0.0110)], 'bronze_g', seg=16, M=MR)                             # 骹
loft(P, [(0, 0, XTOP + 0.035, 0.0058, 0.0105), (0, 0, XTOP + 0.085, 0.0062, 0.0235), (0, 0, XTOP + 0.130, 0.0058, 0.0275),
         (0, 0, XTOP + 0.230, 0.0044, 0.0180), (0, 0, XTOP + 0.335, 0.0012, 0.0025)], 'bronze_g', seg=8, M=MR, n=1.0, smooth=False)   # 刺
XZ = XTOP - 0.085
MXB = MR @ T(0, 0, XZ) @ Rx(-90, 4)                                                                   # 橫枝: 援 (長的一邊) 與內 (短的一邊)
loft(P, [(0, 0.000, -0.150, 0.0012, 0.0030), (0, 0.000, -0.105, 0.0034, 0.0150), (0, 0.000, -0.030, 0.0046, 0.0215), (0, 0.000, 0.030, 0.0052, 0.0255),
         (0, -0.003, 0.120, 0.0048, 0.0235), (0, -0.002, 0.215, 0.0036, 0.0170), (0, 0.004, 0.285, 0.0012, 0.0028)],
     'bronze_g', seg=8, M=MXB, n=1.0, smooth=False)
loft(P, [(0, 0, XZ - 0.040, SR + 0.0040, SR + 0.0040), (0, 0, XZ - 0.034, SR + 0.0052, SR + 0.0052), (0, 0, XZ + 0.034, SR + 0.0052, SR + 0.0052),
         (0, 0, XZ + 0.040, SR + 0.0040, SR + 0.0040)], 'bronze_g', seg=16, M=MR, caps=(False, False))   # 橫枝穿過的箍
for z in (XTOP - 0.200, XTOP - 0.235):
    wrap_cord(P, MR, z)


def shade_qi():
    for n, w in (('qi_robe', 260), ('qi_trim', 300)):
        shade(n, var=0.20, nscale=14, bump=1.1, bscale=1400, rvar=0.03, dirt=0.30, mud=0.80, ao=0.65, weave=w)
    shade('qi_trous', var=0.20, nscale=14, bump=0.9, bscale=1400, rvar=0.03, dirt=0.32, mud=0.60, ao=0.65, weave=330)
    shade('feather', var=0.30, nscale=160, bump=0.5, bscale=1500, rvar=0.06, ao=0.4, stretch=(0.25, 1.4, 2.6),
          second=((0.060, 0.034, 0.020), 0.85, 0.0, 0.50))
    shade('quill', var=0.15, nscale=200, bump=0.2, bscale=900, rvar=0.05, ao=0.3)
