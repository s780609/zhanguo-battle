"""
戰國 戰車 (單輈雙輪, 一車三乘) —— 車體; 馬與乘員是另外的模型 (horse.gltf / che_bing.gltf)
執行:  python build_chariot.py (pip 的 bpy)    需要同資料夾的 soldier_core.py、dims.py、organic/
輸出: chariot.blend (含程序化材質) / chariot.gltf (烘好的貼圖)

座標: Z 向上, 車頭朝 -Y, 車左 = +X, 單位公尺, 原點在兩輪中間的地面。
骨頭: root / body (車輿, 可上下顛) / wheel.L wheel.R (繞車軸轉) / pole (輈與衡軛) /
      seat.L seat.C seat.R (車左弓手、御者、車右戟兵站的位置) / hitch.L hitch.R (兩匹服馬的位置, 在地面)
部件各自獨立: Box (車輿) / Axle (軸) / Wheel.L / Wheel.R / Pole (輈、衡、軛) / Reins (轡繩, 可隱藏)
Box_Near / Box_Far = 遊戲用的車輿, 近看 / 中遠距離, 和 Box 三選一 (在 .blend 裡是隱藏的; glTF 各自一個檔 parts/box_near.gltf、parts/box_far.gltf)
"""
import soldier_core as core
from soldier_core import *
from soldier_core import _finish

R_WHEEL, AXLE_Z, TRACK = 0.68, 0.68, 0.98        # 輪半徑 / 軸高 / 輪心 x
FLOOR_Z, RAIL_Z = 0.88, 1.66                     # 車底板頂面 / 欄杆頂
BX, Y0, Y1 = 0.81, -0.95, 0.84                   # 車輿半寬 / 前緣 / 後緣
YOKE_Y, YOKE_Z, HORSE_X = -2.78, 1.55, 0.43      # 衡的位置 / 兩匹服馬離中線的距離
HORSE_Y = YOKE_Y + 0.40                          # 馬的原點 (軀幹中段下方的地面): 軛叉在鬐甲前的頸根 (馬局部 Y=-0.40)
SEATS = {'L': (0.50, 0.10), 'C': (0.0, -0.30), 'R': (-0.50, 0.10)}

DRIVE_HANDS = core.drive_hands()                 # 御者握繩的位置 (相對於站立點); 要在清掉人體骨架之前算
BONES.clear()
bone('root', (0, 0, 0), (0, 0.3, 0), None)
bone('body', (0, 0, AXLE_Z), (0, 0, AXLE_Z + 0.3), 'root')
bone('wheel.L', (TRACK, 0, AXLE_Z), (TRACK + 0.3, 0, AXLE_Z), 'root')
bone('wheel.R', (-TRACK, 0, AXLE_Z), (-TRACK - 0.3, 0, AXLE_Z), 'root')
bone('pole', (0, Y0, 0.775), (0, YOKE_Y, YOKE_Z - 0.08), 'body')
for k, (x, y) in SEATS.items():
    bone('seat.' + k, (x, y, FLOOR_Z), (x, y - 0.2, FLOOR_Z), 'body')
for k, s in (('L', 1), ('R', -1)):
    bone('hitch.' + k, (s * HORSE_X, HORSE_Y, 0), (s * HORSE_X, HORSE_Y - 0.3, 0), 'root')

mat('cw_x', (0.200, 0.120, 0.060), 0.72)         # 木料, 木紋沿 X / Y / Z
mat('cw_y', (0.200, 0.120, 0.060), 0.72)
mat('cw_z', (0.190, 0.115, 0.058), 0.72)
mat('cw_r', (0.210, 0.130, 0.066), 0.70)         # 輪輻、輪牙
mat('wicker', (0.300, 0.200, 0.100), 0.80)       # 編竹 / 藤的車廂壁
mat('cfit', (0.060, 0.110, 0.080), 0.60, 0.6)    # 青銅飾件 (綠鏽)
mat('rein', (0.060, 0.032, 0.018), 0.70)
mat('far_wood', (0.099, 0.061, 0.032), 0.74)     # Box_Far、Box_Near 用的: 烘完的平均色調成和近看版 (連陰影、髒污在內) 一樣, 兩個版本切換時顏色才一致
mat('far_wicker', (0.165, 0.111, 0.057), 0.80)
mat('far_cfit', (0.152, 0.139, 0.071), 0.60, 0.4)


def beam(P, a, b, w, h, mat_name, up=(0, 0, 1)):
    """方木: a -> b, 截面 w (水平) x h (up 方向)"""
    a, b = Vector(a), Vector(b)
    M = frame(a, b - a, Vector(up).cross(b - a) if abs((b - a).normalized().dot(Vector(up))) < 0.99 else (1, 0, 0))
    L = (b - a).length
    box(P, (0, 0, L / 2), (w, h, L), mat_name, M=M)


def lattice(P, a, b, z0, z1, out):
    """編織的車廂壁: a -> b 的水平線段上, 橫條一上一下繞過直立的樁"""
    a, b, out = Vector(a), Vector(b), Vector(out).normalized()
    L = (b - a).length
    ns = max(2, round(L / 0.105))
    for k in range(1, ns):
        q = a.lerp(b, k / ns)
        tube(P, [Vector((q.x, q.y, z0 - 0.01)), Vector((q.x, q.y, z1 + 0.01))], 0.0085, 'wicker', seg=5)
    rows = round((z1 - z0) / 0.040)
    dz = (z1 - z0) / rows
    npt = ns * 4
    for r in range(rows):
        z = z0 + (r + 0.5) * dz
        pts = [a.lerp(b, i / npt) + out * (0.0105 * sin(pi * (i / npt) * ns + r * pi)) + Vector((0, 0, z + 0.003 * sin(i * 1.7 + r * 2.3)))
               for i in range(npt + 1)]
        ribbon(P, pts, [out] * len(pts), dz * 0.86, 0.007, 'wicker')


def bracket(P, c, sx, sy, sz):
    """包住轉角的青銅飾件 (c = 角柱外角上的點; sx, sy, sz = 往哪個方向延伸)"""
    c = Vector(c)
    box(P, c + Vector((-sx * 0.045, -sy * 0.045, sz * 0.055)), (0.108, 0.108, 0.120), 'cfit')
    box(P, c + Vector((-sx * 0.135, -sy * 0.004, sz * 0.040)), (0.110, 0.012, 0.070), 'cfit')
    box(P, c + Vector((-sx * 0.004, -sy * 0.135, sz * 0.040)), (0.012, 0.110, 0.070), 'cfit')
    for d in (0.105, 0.165):
        stud(P, c + Vector((-sx * d, sy * 0.002, sz * 0.040)), (0, sy, 0), (1, 0, 0), 0.0075, 'bronze')
        stud(P, c + Vector((sx * 0.002, -sy * d, sz * 0.040)), (sx, 0, 0), (0, 1, 0), 0.0075, 'bronze')


# ----------------------------------------------------------------------------
# 車輿
# ----------------------------------------------------------------------------
P = part('Box', 'body')
nplank = 9
pw = 2 * (BX - 0.035) / nplank
for k in range(nplank):                                                                              # 底板 (順著車身的木板)
    x = -(BX - 0.035) + (k + 0.5) * pw
    box(P, (x, (Y0 + Y1) / 2, FLOOR_Z - 0.0225 - 0.002 * (k % 2)), (pw - 0.006, Y1 - Y0 - 0.02, 0.045), 'cw_y')
FZ = FLOOR_Z - 0.045 - 0.045                                                                         # 軫 (底框) 的中心高
for s in (1, -1):
    beam(P, (s * (BX - 0.04), Y0, FZ), (s * (BX - 0.04), Y1, FZ), 0.09, 0.09, 'cw_y')
for y in (Y0 + 0.055, Y1 - 0.055, -0.05):
    beam(P, (-BX + 0.05, y, FZ - 0.004), (BX - 0.05, y, FZ - 0.004), 0.09, 0.09, 'cw_x')
PX, PY0, PY1 = BX - 0.035, Y0 + 0.035, Y1 - 0.035                                                    # 角柱中心
ZB, ZT = FLOOR_Z + 0.035, RAIL_Z - 0.035                                                             # 下橫木 / 上橫木的中心高
posts = [(s * PX, y) for s in (1, -1) for y in (PY0, PY1, (PY0 + PY1) / 2)] + [(s * 0.27, PY0) for s in (1, -1)] + [(s * 0.36, PY1) for s in (1, -1)]
for x, y in posts:
    beam(P, (x, y, FLOOR_Z - 0.02), (x, y, RAIL_Z + (0.03 if abs(x) > 0.5 and y != (PY0 + PY1) / 2 else 0.006)), 0.07, 0.07, 'cw_z', up=(0, 1, 0))
for z in (ZB, ZT):
    for s in (1, -1):
        beam(P, (s * PX, PY0, z), (s * PX, PY1, z), 0.058, 0.07, 'cw_y')                             # 兩側
        beam(P, (s * PX, PY1, z), (s * 0.36, PY1, z), 0.058, 0.065, 'cw_x')                           # 後: 中間留上下車的缺口
    beam(P, (-PX, PY0, z), (PX, PY0, z), 0.058, 0.065, 'cw_x')                                        # 前
LZ0, LZ1 = FLOOR_Z + 0.075, RAIL_Z - 0.075
for s in (1, -1):
    ym = (PY0 + PY1) / 2
    lattice(P, (s * PX, PY0 + 0.035, 0), (s * PX, ym - 0.035, 0), LZ0, LZ1, (s, 0, 0))
    lattice(P, (s * PX, ym + 0.035, 0), (s * PX, PY1 - 0.035, 0), LZ0, LZ1, (s, 0, 0))
    lattice(P, (s * (PX - 0.035), PY0, 0), (s * 0.305, PY0, 0), LZ0, LZ1, (0, -1, 0))
    lattice(P, (s * (PX - 0.035), PY1, 0), (s * 0.395, PY1, 0), LZ0, LZ1, (0, 1, 0))
nb = 5
bh = (LZ1 - LZ0 + 0.01) / nb
for k in range(nb):                                                                                  # 前壁中段的木板
    box(P, (0, PY0 + 0.004 * (k % 2), LZ0 - 0.005 + (k + 0.5) * bh), (0.47, 0.028, bh - 0.007), 'cw_x')
beam(P, (0, PY0 - 0.022, LZ0), (0, PY0 - 0.022, LZ1), 0.05, 0.02, 'cw_z', up=(0, 1, 0))               # 壓條
for s in (1, -1):
    for y, sy in ((Y0, -1), (Y1, 1)):
        bracket(P, (s * BX, y, RAIL_Z - 0.09), s, sy, 1)
        bracket(P, (s * BX, y, FLOOR_Z + 0.03), s, sy, -1)
    box(P, (s * 0.36, PY1, RAIL_Z - 0.02), (0.085, 0.085, 0.10), 'cfit')                             # 缺口兩旁的柱頭
    box(P, (s * 0.36, PY1, FLOOR_Z + 0.03), (0.085, 0.085, 0.07), 'cfit')
    beam(P, (s * 0.24, Y1 - 0.03, FZ), (s * 0.24, Y1 + 0.02, 0.60), 0.035, 0.035, 'cw_z', up=(0, 1, 0))   # 車後的踏階
beam(P, (-0.27, Y1 + 0.02, 0.60), (0.27, Y1 + 0.02, 0.60), 0.045, 0.035, 'cw_x')
beam(P, (-0.27, Y1 - 0.01, 0.705), (0.27, Y1 - 0.01, 0.705), 0.035, 0.03, 'cw_x')

# ----------------------------------------------------------------------------
# 遊戲用的車輿: 外形和尺寸同 Box。Box 的藤條又細又多, 減面以後是一團斷掉的線; 這兩個的欄壁是連續的一整片, 直接就是低面數, 不必再減
#   Box_Far   每面壁五根粗橫條, 不到六百個三角形
#   Box_Near  外側做出一上一下繞過直樁的編織, 內側同 Box_Far, 約三千個三角形
# ----------------------------------------------------------------------------
def quads(P, faces, mat_name):
    _finish(P, [P.bm.faces.new(f) for f in faces], mat_name, False)


def plate(P, a, b, prof):
    """欄壁的一段: 側面輪廓 prof = [(離牆心多遠, 高, 到下一點那一面的材質)], 沿 a -> b 拉出去 (站在外面看, a 在左)"""
    a, b = Vector(a), Vector(b)
    out = (b - a).normalized().cross(Vector((0, 0, 1)))
    rows = [[P.bm.verts.new(q + out * d + Vector((0, 0, z))) for q in (a, b)] for d, z, _ in prof]
    for r, t, (_, _, m) in zip(rows, rows[1:], prof):
        if m:
            quads(P, [(r[0], r[1], t[1], t[0])], m)


def weave(P, a, b, z0, z1, rows=12, d=0.0115):
    """編織面: 每條藤一整片, 在直樁前後一上一下; 上下兩條之間的落差也補成面, 沒有縫"""
    a, b = Vector(a), Vector(b)
    out = (b - a).normalized().cross(Vector((0, 0, 1)))
    n, dz = max(2, round((b - a).length / 0.105)), (z1 - z0) / rows
    last = None
    for r in range(rows):
        lo, hi = [[P.bm.verts.new(a.lerp(b, c / n) + out * (d * (-1) ** (r + c)) + Vector((0, 0, z0 + (r + t) * dz))) for c in range(n + 1)] for t in (0.06 if r else 0.0, 0.94 if r < rows - 1 else 1.0)]
        fs = [(lo[c], lo[c + 1], hi[c + 1], hi[c]) for c in range(n)]
        if last:
            fs += [(last[c], last[c + 1], lo[c + 1], lo[c]) for c in range(n)]
        quads(P, fs, 'wicker')
        last = hi
    for c in range(1, n):                                                                            # 直樁: 藤從它後面繞過的地方看得到
        q = a.lerp(b, c / n)
        u = (b - a).normalized() * 0.009
        v = [[P.bm.verts.new(q + e + Vector((0, 0, z))) for e in (-u, out * 0.010, u)] for z in (z0, z1)]
        quads(P, [(v[0][k], v[0][k + 1], v[1][k + 1], v[1][k]) for k in (0, 1)], 'wicker')


def slab(P, lo, hi, mat_name, skip=''):
    """方塊, 省掉看不到的面 (skip 例如 '-z+x')"""
    v = [P.bm.verts.new((x, y, z)) for z in (lo[2], hi[2]) for x, y in ((lo[0], lo[1]), (hi[0], lo[1]), (hi[0], hi[1]), (lo[0], hi[1]))]
    for name, f in (('-z', (3, 2, 1, 0)), ('+z', (4, 5, 6, 7)), ('-y', (0, 1, 5, 4)), ('+x', (1, 2, 6, 5)), ('+y', (2, 3, 7, 6)), ('-x', (3, 0, 4, 7))):
        if name not in skip:
            quads(P, [[v[i] for i in f]], mat_name)


def low_box(name, near):
    P = part(name, 'body')
    P.wound = True
    W, R0, R1, R2, R3 = 'far_wood', FLOOR_Z, ZB + 0.035, ZT - 0.035, RAIL_Z                          # 下橫木的底 / 頂, 上橫木的底 / 頂
    step = (R2 - R1) / 5
    foot, head = [(0.029, R0, W), (0.029, R1, W)], [(0.029, R2, W), (0.029, R3, W), (-0.029, R3, W), (-0.029, R2, W)]
    bars = [q for k in range(5) for q in ((0.004, R1 + k * step, 'far_wicker'), (0.022, R1 + (k + 0.5) * step, 'far_wicker'))]
    if near:                                                                                         # 外側換成編織, 內側才看得到粗橫條
        woven = foot + [(-0.014, R1, None), (-0.014, R2, W)] + head + [(-0.0112 - 0.7 * d, R1 + R2 - z, m) for d, z, m in bars] + [(-0.014, R1, W), (-0.029, R1, W), (-0.029, R0, W)]
        gap = (R2 - R1) / 5                                                                          # 前壁中段的五塊木板, 板縫是淺溝
        plank = foot + [q for k in range(5) for q in ((0.010, R1 + k * gap, W), (0.017, R1 + k * gap + 0.007, W), (0.017, R1 + (k + 1) * gap - 0.007, W))] \
            + [(0.010, R2, W)] + head + [(-0.014, R2, W), (-0.014, R0, W)]
    else:
        woven = foot + bars + [(0.004, R2, W)] + head + [(-0.010, R2, 'far_wicker'), (-0.010, R0, 'far_wicker')]
        plank = foot + [(0.016, R1, W), (0.016, R2, W)] + head + [(-0.014, R2, W), (-0.014, R0, W)]
    ym = (PY0 + PY1) / 2
    # 每片欄壁都伸到柱子的中心: 遠看連柱子都減掉的時候, 片和片之間也不會露縫
    for a, b, prof in (((PX, PY0), (PX, PY1), woven), ((-PX, PY1), (-PX, PY0), woven), ((-PX, PY0), (-0.27, PY0), woven), ((-0.27, PY0), (0.27, PY0), plank),
                       ((0.27, PY0), (PX, PY0), woven), ((PX, PY1), (0.36, PY1), woven), ((-0.36, PY1), (-PX, PY1), woven)):
        a, b = Vector((*a, 0)), Vector((*b, 0))
        plate(P, a, b, prof)
        if near and prof is woven:
            u, mid = (b - a).normalized() * 0.034, [a.lerp(b, 0.5)] if a.x == b.x else []             # 編織在柱子之間才有
            for p0, p1 in zip([a] + mid, mid + [b]):
                weave(P, p0 + u, p1 - u, R1, R2)
    for x, y in posts:
        corner, gate = abs(x) > 0.5 and y != ym, y == PY1 and abs(x) < 0.5
        slab(P, (x - 0.035, y - 0.035, FLOOR_Z - 0.02), (x + 0.035, y + 0.035, RAIL_Z - (0.06 if corner else -0.006)), W, '-z+z' if corner or gate else '-z')
    slab(P, (-0.027, PY0 - 0.032, R1), (0.027, PY0 - 0.010, R2), W, '-z+z+y')                        # 前壁的壓條
    slab(P, (-BX - 0.005, Y0, FZ - 0.045), (BX + 0.005, Y1, FLOOR_Z), W, '+z' if near else '')       # 底框和底板併成一塊
    if near:
        for k in range(nplank):                                                                      # 底板一條一條的木板
            x0, x1 = [(BX + 0.005) * (2 * i / nplank - 1) for i in (k, k + 1)]
            plate(P, (x0, 0, FLOOR_Z), (x1, 0, FLOOR_Z), [(-Y0, 0, W), (-Y1, 0, W)])
    for s in (1, -1):
        for y, sy in ((Y0, -1), (Y1, 1)):
            for top, z0, z1, w0, w1 in ((True, RAIL_Z - 0.095, RAIL_Z + 0.03, RAIL_Z - 0.085, RAIL_Z - 0.015), (False, FLOOR_Z - 0.085, FLOOR_Z + 0.035, FLOOR_Z - 0.045, FLOOR_Z + 0.025)):
                # 包角: 一個方塊往兩邊各伸出一片, 連成一體
                X, Yy = (s * (BX + 0.009), s * (BX - 0.099)), (y + sy * 0.009, y - sy * 0.099)
                v = {(i, j, k): P.bm.verts.new((X[i], Yy[j], (z0, z1)[k])) for i in (0, 1) for j in (0, 1) for k in (0, 1)}
                wx = [P.bm.verts.new((s * (BX - 0.190), y + sy * 0.003, z)) for z in (w0, w1)]
                wy = [P.bm.verts.new((s * (BX + 0.003), y - sy * 0.190, z)) for z in (w0, w1)]
                ex, ey = [P.bm.verts.new((q.co.x, q.co.y, RAIL_Z - 0.004)) for q in (v[1, 0, 1], v[0, 1, 1])] if top else (v[1, 0, 1], v[0, 1, 1])   # 伸出去的兩片不高過橫木, 不然從車裡看得到背面
                fs = [(v[0, 0, 0], v[1, 0, 0], v[1, 0, 1], v[0, 0, 1]), (v[1, 0, 0], wx[0], wx[1], ex), (v[0, 1, 0], v[0, 0, 0], v[0, 0, 1], v[0, 1, 1]),
                      (wy[0], v[0, 1, 0], ey, wy[1]), (v[0, 0, 1], v[1, 0, 1], v[1, 1, 1], v[0, 1, 1])]
                fs += [(v[1, 1, 0], v[0, 1, 0], v[0, 1, 1], v[1, 1, 1]), (v[1, 0, 0], v[1, 1, 0], v[1, 1, 1], v[1, 0, 1])] if top else [(v[0, 1, 0], v[1, 1, 0], v[1, 0, 0], v[0, 0, 0])]
                quads(P, [f if s * sy > 0 else f[::-1] for f in fs], 'far_cfit')
        slab(P, (s * 0.36 - 0.0425, PY1 - 0.0425, RAIL_Z - 0.07), (s * 0.36 + 0.0425, PY1 + 0.0425, RAIL_Z + 0.03), 'far_cfit', '-z')
        slab(P, (s * 0.36 - 0.0425, PY1 - 0.0425, FLOOR_Z - 0.005), (s * 0.36 + 0.0425, PY1 + 0.0425, FLOOR_Z + 0.065), 'far_cfit', '-z+z')
        slab(P, (s * 0.24 - 0.018, Y1 - 0.012, 0.60), (s * 0.24 + 0.018, Y1 + 0.024, FZ), W, '-z+z')
    slab(P, (-0.27, Y1 - 0.0025, 0.583), (0.27, Y1 + 0.042, 0.617), W)                               # 踏階
    slab(P, (-0.27, Y1 - 0.0275, 0.690), (0.27, Y1 + 0.0075, 0.720), W)


low_box('Box_Far', False)
low_box('Box_Near', True)

# ----------------------------------------------------------------------------
# 車軸 + 伏兔 + 軎轄
# ----------------------------------------------------------------------------
P = part('Axle', 'body')
MA = T(0, 0, AXLE_Z) @ Ry(90, 4)                 # local z = 世界 +X
loft(P, [(0, 0, -1.12, 0.040, 0.040), (0, 0, -0.70, 0.048, 0.048), (0, 0, 0.70, 0.048, 0.048), (0, 0, 1.12, 0.040, 0.040)], 'cw_x', seg=14, M=MA)
for s in (1, -1):
    box(P, (s * 0.56, 0, AXLE_Z + 0.062), (0.13, 0.36, 0.07), 'cw_y', taper=0.85)                    # 伏兔
    for z in (0.05, 0.20):
        tube(P, [(s * 0.56 + 0.07 * cos(a), -0.12 + z, AXLE_Z + 0.02 + 0.075 * sin(a)) for a in [2 * pi * k / 12 for k in range(12)]], 0.008, 'rein', seg=5, closed=True)
    loft(P, [(0, 0, s * 1.115, 0.052, 0.052), (0, 0, s * 1.16, 0.050, 0.050), (0, 0, s * 1.25, 0.040, 0.040), (0, 0, s * 1.275, 0.046, 0.046),
             (0, 0, s * 1.295, 0.030, 0.030)], 'cfit', seg=14, M=MA)                                 # 軎 (軸頭銅套)
    beam(P, (s * 1.185, 0, AXLE_Z - 0.075), (s * 1.185, 0, AXLE_Z + 0.095), 0.016, 0.022, 'bronze', up=(0, 1, 0))   # 轄 (插銷)

# ----------------------------------------------------------------------------
# 車輪 (20 輻)
# ----------------------------------------------------------------------------
def wheel(s):
    P = part('Wheel' + ('.L' if s > 0 else '.R'), 'wheel' + ('.L' if s > 0 else '.R'))
    MW = T(s * TRACK, 0, AXLE_Z) @ Ry(90 * s, 4)                                                     # local z = 往外
    loft(P, [(0, 0, -0.19, 0.058, 0.058), (0, 0, -0.17, 0.074, 0.074), (0, 0, -0.07, 0.104, 0.104), (0, 0, 0.0, 0.114, 0.114),
             (0, 0, 0.07, 0.100, 0.100), (0, 0, 0.11, 0.076, 0.076), (0, 0, 0.13, 0.058, 0.058)], 'cw_x', seg=20, M=MW)   # 轂
    for z, r in ((-0.165, 0.0785), (-0.10, 0.097), (0.095, 0.088)):
        band(P, (0, 0), z - 0.012, z + 0.012, r, r, 'cfit', M=MW, seg=20)
    RI, RO, W = 0.604, R_WHEEL, 0.066
    for rings in ([(0, 0, -W / 2, RO, RO), (0, 0, W / 2, RO, RO)], [(0, 0, W / 2, RI, RI), (0, 0, -W / 2, RI, RI)],
                  [(0, 0, -W / 2, RI, RI), (0, 0, -W / 2, RO, RO)], [(0, 0, W / 2, RO, RO), (0, 0, W / 2, RI, RI)]):
        loft(P, rings, 'cw_r', seg=60, M=MW, caps=(False, False))                                    # 牙 (輪圈)
    for k in range(20):
        MSp = MW @ Rz(18 * k + 9, 4) @ Ry(90, 4)                                                     # local z = 徑向
        loft(P, [(0, 0, 0.095, 0.020, 0.015), (0, 0, 0.30, 0.016, 0.013), (0, 0, RI + 0.006, 0.014, 0.012)], 'cw_r', seg=6, M=MSp)
    for k in range(5):                                                                               # 輪牙接縫上的銅箍
        MC = MW @ Rz(72 * k + 20, 4)
        box(P, (0, (RI + RO) / 2, 0), (0.050, RO - RI + 0.012, W + 0.012), 'cfit', M=MC)
        for d in (-0.014, 0.014):
            stud(P, MC @ Vector((d, (RI + RO) / 2, W / 2 + 0.006)), MC.to_3x3() @ Vector((0, 0, 1)), (1, 0, 0), 0.006, 'bronze')


wheel(1)
wheel(-1)

# ----------------------------------------------------------------------------
# 輈 (車轅) + 衡 + 軛
# ----------------------------------------------------------------------------
P = part('Pole', 'pole')
path = [(0, Y1 - 0.02, 0.775), (0, 0.0, 0.775), (0, Y0, 0.775), (0, -1.30, 0.775), (0, -1.68, 0.840), (0, -2.02, 0.990),
        (0, -2.32, 1.180), (0, -2.58, 1.365), (0, YOKE_Y, YOKE_Z - 0.075), (0, YOKE_Y - 0.10, YOKE_Z - 0.035)]
sm = []
for i in range(len(path) - 1):                                                                       # 加密成平滑曲線
    p0, p1, p2, p3 = [Vector(path[max(0, min(len(path) - 1, j))]) for j in (i - 1, i, i + 1, i + 2)]
    for t in (0, 0.25, 0.5, 0.75):
        sm.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
sm.append(Vector(path[-1]))
tube(P, sm, [0.046 - 0.012 * i / (len(sm) - 1) for i in range(len(sm))], 'cw_y', seg=12, up=(1, 0, 0))
loft(P, [(0, 0, 0, 0.049, 0.049), (0, 0, 0.09, 0.049, 0.049)], 'cfit', seg=12, M=frame(Vector((0, Y0 + 0.01, 0.775)), (0, -1, 0)))    # 輈與輿相接處的銅箍
loft(P, [(0, 0, -0.02, 0.037, 0.037), (0, 0, 0.05, 0.036, 0.036), (0, 0, 0.075, 0.020, 0.020)], 'cfit', seg=12,
     M=frame(sm[-1], sm[-1] - sm[-3]))                                                               # 輈首銅飾
YH = 0.74                                                                                            # 衡的半長
bar = [Vector((x, YOKE_Y, YOKE_Z + 0.055 * abs(x / YH) ** 3)) for x in [YH * (k / 20 - 1) for k in range(41)]]
tube(P, bar, [0.030 - 0.010 * abs(k / 20 - 1) ** 2 for k in range(41)], 'cw_x', seg=10)
for s in (1, -1):
    loft(P, [(0, 0, -0.02, 0.023, 0.023), (0, 0, 0.035, 0.022, 0.022), (0, 0, 0.06, 0.012, 0.012)], 'cfit', seg=10,
         M=frame(bar[0 if s < 0 else -1], bar[0 if s < 0 else -1] - bar[2 if s < 0 else -3]))        # 衡末銅飾
    for dx in (-0.115, 0.115):                                                                       # 轙 (穿轡繩的銅環)
        c = Vector((s * HORSE_X + dx, YOKE_Y, YOKE_Z + 0.055 * abs((s * HORSE_X + dx) / YH) ** 3 + 0.045))
        tube(P, [c + Vector((0.020 * cos(a), 0, 0.022 * sin(a))) for a in [2 * pi * k / 12 for k in range(12)]], 0.0045, 'bronze', seg=5, closed=True)
    # 軛: 叉在馬頸上的人字形木叉
    top = Vector((s * HORSE_X, YOKE_Y, YOKE_Z - 0.01))
    for d in (1, -1):
        leg = [top + Vector((0, 0, 0.03)), top + Vector((d * 0.070, 0, -0.05)), top + Vector((d * 0.140, 0.005, -0.15)),
               top + Vector((d * 0.200, 0.012, -0.27)), top + Vector((d * 0.235, 0.014, -0.35)), top + Vector((d * 0.262, 0.010, -0.385)),
               top + Vector((d * 0.296, 0.004, -0.375))]
        tube(P, leg, [0.020, 0.020, 0.019, 0.017, 0.016, 0.014, 0.011], 'cw_z', seg=8, up=(0, 1, 0))
        sphere(P, leg[-1], 0.015, 'cfit', seg=8, rings=5)
    band(P, (0, 0), -0.018, 0.018, 0.034, 0.034, 'rein', M=frame(top + Vector((0, 0, 0.012)), (1, 0, 0)), seg=12)   # 軛綁在衡上的皮繩
loft(P, [(0, 0, -0.05, 0.036, 0.036), (0, 0, 0.05, 0.036, 0.036)], 'cfit', seg=12, M=frame(Vector((0, YOKE_Y, YOKE_Z)), (1, 0, 0)))   # 衡中央的銅箍
for k in range(5):
    a0 = k * 0.9
    tube(P, [Vector((-0.045 + 0.022 * k + 0.004 * j / 12, YOKE_Y + 0.052 * cos(2 * pi * j / 12 + a0), YOKE_Z - 0.035 + 0.062 * sin(2 * pi * j / 12 + a0)))
             for j in range(13)], 0.0065, 'rein', seg=5)                                             # 衡綁在輈上的皮繩

# ----------------------------------------------------------------------------
# 轡繩: 由衡上的環拉到御者手裡 (獨立部件, 不需要可以隱藏)
# ----------------------------------------------------------------------------
P = part('Reins', 'body')
HANDS = DRIVE_HANDS
sx, sy = SEATS['C']
for s in (1, -1):
    hand = Vector((sx, sy, FLOOR_Z)) + HANDS[0 if s > 0 else 1]
    for j, dx in enumerate((-0.115, 0.115)):
        ring = Vector((s * HORSE_X + dx, YOKE_Y, YOKE_Z + 0.055 * abs((s * HORSE_X + dx) / YH) ** 3 + 0.045))
        pts = []
        for i in range(25):
            t = i / 24
            q = ring.lerp(hand + Vector((0.006 * (j * 2 - 1), 0, 0)), t)
            q.z -= (0.30 + 0.05 * j) * 4 * t * (1 - t) * (1 - 0.45 * t)                              # 鬆垂
            pts.append(q)
        tube(P, pts, [(0.0030, 0.0075)] * 25, 'rein', seg=4, up=(0, 0, 1))

# ----------------------------------------------------------------------------
# 骨架 / 動作 / 材質 / 匯出
# ----------------------------------------------------------------------------
build_rig('Chariot')
core.arm.animation_data_create()
make_action('Rest', [(1, {})])
make_action('Roll', [(1 + 2 * k, {'wheel.L': Rx(15 * k), 'wheel.R': Rx(15 * k),
                                  'body': Rx(0.5 * sin(2 * pi * k / 12)), 'pole': Rx(-0.5 * sin(2 * pi * k / 12))}) for k in range(25)])   # 輪轉一圈 (48 格), 可循環
core.arm.animation_data.action = bpy.data.actions['Rest']
scene.frame_start, scene.frame_end = 1, 49
scene.frame_set(1)


def shade_chariot():
    W = dict(var=0.36, nscale=55, bump=0.55, bscale=240, rvar=0.14, bevel=0.0025, ao=0.75, dirt=0.40)
    shade('cw_x', stretch=(0.05, 1.0, 1.0), **W)
    shade('cw_y', stretch=(1.0, 0.05, 1.0), **W)
    shade('cw_z', stretch=(1.0, 1.0, 0.05), **W)
    shade('cw_r', var=0.34, nscale=40, bump=0.5, bscale=300, rvar=0.14, bevel=0.002, ao=0.7, dirt=0.45)
    shade('wicker', var=0.30, nscale=90, bump=0.6, bscale=700, rvar=0.10, bevel=0.0015, ao=0.85, dirt=0.40)
    shade('cfit', var=0.32, nscale=38, bump=0.40, bscale=260, rvar=0.16, bevel=0.002, ao=0.7,
          second=((0.20, 0.12, 0.04), 0.42, 1.0, 0.60), edge=((0.50, 0.34, 0.12), 0.6))
    shade('rein', var=0.30, nscale=60, bump=0.4, bscale=500, rvar=0.15, ao=0.6)
    for n in ('far_wood', 'far_wicker', 'far_cfit'):                                                 # 頂點很少, 陰影壓淡一點, 不然整面板都是接縫的暗色
        shade(n, var=0.16, nscale=9, ao=0.20)


set_atlas({
    'ChariotBox': (4096, ('Box$',)),
    'ChariotRun': (2048, ('Axle', 'Wheel', 'Pole', 'Reins')),
    'ChariotFar': (512, ('Box_Far',)),
    'ChariotNear': (1024, ('Box_Near',)),
}, heads=False)
core.BAKE_ALT += ('Box_Far', 'Box_Near')         # 三個車輿疊在同一處, 烘的時候互相藏起來
core.BAKE_HIDE['ChariotFar'] = core.BAKE_HIDE['ChariotNear'] = ('Box', 'Axle', 'Wheel', 'Pole', 'Reins')


def hide_low():
    for n in ('Box_Far', 'Box_Near'):
        o = bpy.data.objects[n]
        o.hide_viewport = o.hide_render = True

if __name__ == '__main__':
    finish('chariot', ('Box_Far', 'Box_Near'), [('Box_Far', 'parts/box_far', None), ('Box_Near', 'parts/box_near', None)], export_heads=False, shade_extra=shade_chariot, pre_save=hide_low)
