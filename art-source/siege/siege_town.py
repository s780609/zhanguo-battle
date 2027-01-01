"""城裡的東西：民居、圓糧倉、官署、中央旗臺。原點都在地面正中央，正面朝 +x；給的尺寸連屋簷算在內。"""
import math
import random

import numpy as np

from siege_core import BEAM, BRONZE, DARK, EARTH, GOLD, PALE, PATH, PLANK, PLASTER, POST, ROPE, STONE, THATCH, WOOD, Mesh, rgb, unit, v3
from siege_timber import column, courses, door, gable, hay, mud, roof, skirt, stud, window


def _jar(m, x, z, r, h, lod, c=rgb(0x7d6a55)):
    """一口陶甕。"""
    n = (8, 5)[lod]
    prof = ((0, .6), (.45, 1.0), (.88, .66), (1, .72)) if lod == 0 else ((0, .65), (.5, 1.0), (1, .66))
    for (a, p), (b, q) in zip(prof, prof[1:]):
        m.rod((x, a * h, z), (x, b * h, z), r * p, c * (1 - .12 * a), n, r2=r * q, caps='b' if b == 1 else '', ends=DARK)


def housea(lod):
    """茅草頂的小房子，8 × 5，高 4.2。"""
    m = Mesh()
    x0, x1, hz, top = -1.95, 1.55, 3.35, 2.45
    mud(m, x0, x1, -hz, hz, 0, top, lod, 'housea')
    hay(m, -2.5, 2.5, -4, 4, 2.28, (-.1, 4.02, -2.1), (-.1, 4.02, 2.1), lod, 'housea', wide=1.25)
    for x, z in ((x1, hz), (x1, -hz), (x0, hz), (x0, -hz)):      # 四角和門邊的木柱，半埋在牆裡
        if lod < 2:
            m.rod((x, 0, z), (x, top, z), .12, WOOD * 1.05, (6, 4)[lod], caps='', turn=.4)
    door(m, x1 - .02, .02, -.75, 1.05, 1.85, lod)
    window(m, x1 - .03, 1.05, 1.55, 1.0, .7, lod)
    if lod < 2:
        for z in (-2.3, 2.3) if lod == 0 else ():      # 前簷下兩根細柱子
            m.rod((2.12, 0, z), (2.12, 2.2, z), .07, WOOD * 1.2, 6, caps='')
        if lod == 0:
            m.beam((2.12, 2.08, -2.9), (2.12, 2.08, 2.9), .11, .13, BEAM * 1.2, ends=PALE * .8)
        _jar(m, 1.95, .55, .24, .62, lod)
    if lod == 0:
        _jar(m, 1.98, 1.02, .17, .42, lod)
        r = random.Random('wood')
        for k, n in enumerate((4, 3, 2)):     # 牆邊一堆柴
            for i in range(n):
                m.rod((-1.1 + (i + k / 2) * .24, .1 + k * .19, hz + .02), (-1.1 + (i + k / 2) * .24, .1 + k * .19, hz + .5 + r.uniform(-.06, .06)), .11, PLANK * r.uniform(.75, 1.05), 5, caps='b', ends=PALE * .8, turn=r.random())
    return m


def houseb(lod):
    """灰瓦頂的房子，12 × 6，高 5.0；前面一道簷廊。"""
    m = Mesh()
    x0, x1, hz, top, y, ridge = -2.35, 1.45, 5.45, 2.7, 2.62, 4.66
    mud(m, x0, x1, -hz, hz, 0, top, lod, 'houseb', color=EARTH * 1.03)
    a, b, under = x0 + .06, x1 - .06, lambda x: y + (3 - abs(x)) * (ridge - y) / 3 - .08      # 屋頂厚 .16，牆頂埋在中間
    for s in (-1, 1):                         # 山牆
        z = s * (hz - .06)
        m.face([(a, top, z), (b, top, z), (b, under(b), z), (0, under(0), z), (a, under(a), z)], [EARTH * 1.02] * 2 + [EARTH * 1.06] * 3, (0, 0, s))
    for x, s in ((a, -1), (b, 1)):            # 前後牆頂到屋頂底下那一截
        m.face([(x, top, -hz + .06), (x, top, hz - .06), (x, under(x), hz - .06), (x, under(x), -hz + .06)], EARTH * 1.02, (s, 0, 0))
    gable(m, -3, 3, -6, 6, y, ridge, lod, 'houseb')
    bays = [-5.1, -3.1, -1.05, 1.05, 3.1, 5.1]
    for z in bays if lod < 2 else bays[::5]:
        column(m, 2.45, z, 0, 2.72 if lod < 2 else 2.8, lod, .1, WOOD * 1.15, sides=(6, 4, 3))
    if lod < 2:
        m.beam((2.45, 2.62, -5.7), (2.45, 2.62, 5.7), .15, .18, BEAM * 1.15, ends=PALE * .8)
        for z in (-hz, hz):
            for x in (x0, x1):
                m.rod((x, 0, z), (x, top, z), .13, WOOD, (6, 4)[lod], caps='', turn=.4)
    if lod == 0:
        for z in bays:
            m.beam((1.4, 2.55, z), (2.62, 2.55, z), .11, .14, BEAM * 1.1, skip='z', ends=PALE * .8)
    door(m, x1 - .02, .03, 0, 1.7, 2.0, lod, 2)
    for z in (-3.1, 3.1):
        window(m, x1 - .03, 1.0, z, 1.35, .85, lod, 6)
    if lod < 2:                               # 簷廊的夯土地面
        m.box((1.3, -.3, -5.55), (2.72, .09, 5.55), PATH * .9, 'xy')
        _jar(m, 2.05, -1.75, .27, .7, lod)
    return m


def granary(lod):
    """圓糧倉（囷）：抹泥的圓牆、圓錐的茅草頂，直徑 5，高 4.5。"""
    m, r = Mesh(), random.Random('granary')
    n, rows = (16, 9, 6)[lod], (6, 2, 1)[lod]
    m.rod((0, -.6, 0), (0, .36, 0), 2.16, STONE * .82, n, r2=2.08, caps='b', ends=STONE * .9)
    y0, y1 = .34, 2.95
    for i in range(rows):
        a, b = y0 + (y1 - y0) * i / rows, y0 + (y1 - y0) * (i + 1) / rows
        rad = lambda y: 1.9 + .1 * math.sin(math.pi * (y - y0) / (y1 - y0) * .8)
        m.rod((0, a, 0), (0, b, 0), rad(a), EARTH * (.98 + (r.uniform(-.045, .045) if lod < 2 else 0)), n, r2=rad(b), caps='')
        if lod == 0 and i in (1, 3):          # 箍在牆外的藤條
            m.rod((0, b - .05, 0), (0, b + .05, 0), rad(b) + .05, WOOD * 1.1, n, caps='ab')
    half = 2.5 / (1 if lod < 2 else .97)
    at = lambda u, t: v3(math.cos(math.tau * u) * (half * (1 - t) + .1 * t), 2.72 + 1.6 * t, math.sin(math.tau * u) * (half * (1 - t) + .1 * t))
    courses(m, at, 16, 4, lod, 'granary', thick=.3, wrap=True)
    k = (8, 5, 4)[lod]                        # 頂上紮起來的草結
    m.rod((0, 4.12, 0), (0, 4.34, 0), .2, ROPE * .9, k, r2=.13, caps='')
    m.rod((0, 4.34, 0), (0, 4.5, 0), .13, THATCH * .9, k, r2=.2, caps='b')
    # 開在高處的倉門，和一架短梯
    m.box((1.7, 1.55, -.42), (2.06, 2.3, .42), WOOD * .95, 'xy' if lod == 2 else 'x')
    if lod < 2:
        for a, b in ((1.47, 1.56), (2.29, 2.39)):
            m.box((1.7, a, -.55), (2.13, b, .55), BEAM * 1.2, 'x')
    if lod == 0:
        for z in (-.55, .46):
            m.box((1.7, 1.56, z), (2.1, 2.29, z + .09), BEAM * 1.1, 'xyY')
        for z in (-.27, .27):
            m.beam((2.42, -.1, z), (2.07, 1.62, z), .07, .08, WOOD * 1.2, up=(1, 0, 0), ends=PALE * .8)
        for i in range(4):
            y = .28 + i * .36
            m.rod((2.345 - i * .073, y, -.33), (2.345 - i * .073, y, .33), .03, PLANK * 1.15, 5, ends=PALE)
    return m


def _steps(m, x0, x1, z0, z1, y, lod):
    """一道臺階：從 x1 的地面往 -x 升到 x0，兩邊有斜的垂帶。"""
    n = (6, 2, 1)[lod]
    if lod == 2:
        m.face([(x1, 0, z0), (x1, 0, z1), (x0, y, z1), (x0, y, z0)], STONE * .92, (1, 1, 0))
    for i in range(n if lod < 2 else 0):
        a, b = x1 + (x0 - x1) * i / n, x1 + (x0 - x1) * (i + 1) / n
        h0, h1 = y * i / n if i else -.3, y * (i + 1) / n
        m.face([(a, h0, z0), (a, h0, z1), (a, h1, z1), (a, h1, z0)], STONE * .8, (1, 0, 0))
        m.face([(a, h1, z0), (a, h1, z1), (b, h1, z1), (b, h1, z0)], STONE * 1.02, (0, 1, 0))
    w = .32
    for z, s in ((z0, -1), (z1, 1)):
        m.prism([(x1 + .12, -.3), (x1 + .12, .1), (x0 - .02, y + .1), (x0 - .02, -.3)] if s > 0 else [(x1 + .12, -.3), (x0 - .02, -.3), (x0 - .02, y + .1), (x1 + .12, .1)], w / 2, STONE * .95, ((1, 0, 0), (0, 1, 0), (0, 0, 1)), at=(0, 0, z + s * w / 2 - s * .01))


def hall(lod):
    """官署：24 × 12，坐在 1.5 高的夯土臺上，兩層屋簷，總高 11。前面兩道臺階（賓主各走一邊）。"""
    m = Mesh()
    P, x0, x1 = 1.5, -6.0, 4.1
    mud(m, x0, x1, -12, 12, 0, P - .14, lod, 'hall', lean=.16, rows=5)
    a = .16                                   # 臺面的邊：一圈石條
    m.box((x0 + a - .06, P - .16, -12 + a - .06), (x1 - a + .06, P, 12 - a + .06), STONE * .95, 'yY')
    m.face([(x0 + a - .06, P, -12 + a - .06), (x1 - a + .06, P, -12 + a - .06), (x1 - a + .06, P, 12 - a + .06), (x0 + a - .06, P, 12 - a + .06)], PATH * .97, (0, 1, 0))
    for z in (-4.35, 4.35):
        _steps(m, x1 - a, 5.85, z - 1.3, z + 1.3, P, lod)
    # ---- 下層：一圈簷柱，裡面是牆
    fx, bx, cz, top = 2.95, -4.75, 10.3, P + 3.35
    wx0, wx1, wz = -4.3, 1.25, 9.1
    mud(m, wx0, wx1, -wz, wz, P - .02, top + .9, lod, 'hallw', lean=0, rows=1, segs=1, color=PLASTER * 1.04)
    zs = list(np.linspace(-cz, cz, 8)) if lod < 2 else [-cz, -4.4, 4.4, cz]
    spots = [(fx, z) for z in zs] + ([(x, s * cz) for s in (-1, 1) for x in (.4, -2.2, bx)] + [(bx, z) for z in zs[2:6:3]] if lod < 2 else [(bx, -cz), (bx, cz)])
    for x, z in spots:
        column(m, x, z, P, top + (-.1 if lod < 2 else .25), lod, .2, sides=(8, 4, 3))
    if lod < 2:
        for p, q in (((fx, -cz - .4), (fx, cz + .4)), ((bx, -cz - .4), (bx, cz + .4)), ((bx - .4, -cz), (fx + .4, -cz)), ((bx - .4, cz), (fx + .4, cz))):
            m.beam((p[0], top, p[1]), (q[0], top, q[1]), .26, .32, BEAM * 1.15, ends=PALE * .72)
    if lod == 0:
        for x, z in spots:                    # 柱頭的斗
            m.box((x - .24, top - .42, z - .24), (x + .24, top - .15, z + .24), BEAM * 1.25, 'Y', taper=(-.1, -.1))
    e = .06                                   # 牆上露出來的木柱和門窗
    if lod == 0:
        for z in zs[1:-1]:
            m.box((wx1 - e, P, z - .14), (wx1 + e, top + .2, z + .14), POST, 'xyY')
    for z in ((zs[2] + zs[3]) / 2, 0, (zs[4] + zs[5]) / 2) if lod < 2 else (0,):
        door(m, wx1, P + .02, z, 2.1 if lod < 2 else 6.5, 2.6, lod, 2)
    for z in ((zs[1] + zs[2]) / 2, (zs[5] + zs[6]) / 2) if lod < 2 else (-5.9, 5.9):
        window(m, wx1, P + .95, z, 1.9, 1.35, lod, 6)
    eave = P + 3.5
    skirt(m, -5.95, 4.3, -11.75, 11.75, eave, -3.55, 1.75, -8.9, 8.9, eave + 1.25, lod, 'halls', wide=.78)
    # ---- 上層：矮一點的牆，一排直櫺窗，四坡頂
    u0, u1, uz, y0, y1 = -3.5, 1.7, 8.85, eave + .8, eave + 2.75
    mud(m, u0, u1, -uz, uz, y0, y1 + .5, lod, 'hallu', lean=0, rows=1, segs=1, color=PLASTER * 1.02)
    m.face([(u0, eave + 1.2, -uz), (u1, eave + 1.2, -uz), (u1, eave + 1.2, uz), (u0, eave + 1.2, uz)], DARK, (0, -1, 0), ao=0)
    zs = np.linspace(-uz + .15, uz - .15, 7)
    if lod < 2:
        for z in zs:
            for x, s in ((u1, 1), (u0, -1))[:2 - lod]:
                m.box((x - e, y0 + .3, z - .13), (x + e, y1 + .1, z + .13), POST, 'xyY' if s > 0 else 'XyY')
        for x, s in ((u1, 1), (u0, -1))[:2 - lod]:
            m.box((x - .09, y1 - .12, -uz - .2), (x + .09, y1 + .08, uz + .2), BEAM * 1.15, 'x' if s > 0 else 'X', ends=PALE * .72)
    for a, b in zip(zs, zs[1:]) if lod < 2 else ((zs[0], zs[-1]),):
        window(m, u1, y0 + .75, (a + b) / 2, abs(b - a) - .75, .72, lod, 4)
    mid = (u0 + u1) / 2
    roof(m, u0 - 1.75, u1 + 1.75, -uz - 1.5, uz + 1.5, y1, (mid, 10.25, -5.9), (mid, 10.25, 5.9), lod, 'hall', gap=.72, rafter=1.6, inner=1.5)
    return m


def drum(lod):
    """中央旗臺：4 × 4、高 1 的臺子，上面一面建鼓，旁邊一個插旗的石座（座口在 (1.25, 1.45, 1.25)）。"""
    m = Mesh()
    mud(m, -2, 2, -2, 2, 0, .9, lod, 'drum', lean=.1, rows=4)
    m.box((-1.94, .88, -1.94), (1.94, 1.0, 1.94), WOOD * 1.1, 'yY')
    k = (4, 2, 1)[lod]
    for i in range(k):                        # 臺面的木板
        z0, z1 = -1.94 + 3.88 * i / k, -1.94 + 3.88 * (i + 1) / k
        m.face([(-1.94, 1.0, z0), (1.94, 1.0, z0), (1.94, 1.0, z1), (-1.94, 1.0, z1)], PLANK * (1.02 if i % 2 else .94), (0, 1, 0))
    if lod == 0:
        for x in (-1.85, 1.85):               # 四角的矮柱
            for z in (-1.85, 1.85):
                m.box((x - .1, .8, z - .1), (x + .1, 1.34, z + .1), POST, 'y', taper=(.03, .03))
        for i in range(3):                    # 後面上臺的木級
            m.box((-2.38 + i * .14, 0, -.5), (-1.9, .3 * (i + 1), .5), PLANK * (.85 + .07 * i), 'yX')
    # ---- 鼓座、立柱、鼓
    px, pz, hub, n = -.25, -.35, 2.75, (16, 8, 6)[lod]      # 邊數要是雙數，鼓身、鼓圈、鼓面的角才對得上
    seat = ((1.0, .62), (1.1, .6), (1.3, .34), (1.46, .2)) if lod == 0 else ((1.0, .6), (1.42, .2))
    for (a, p), (b, q) in zip(seat, seat[1:]):
        m.rod((px, a, pz), (px, b, pz), p, BRONZE * .95, (10, 6, 4)[lod], r2=q, caps='b')
    m.rod((px, 1.3, pz), (px, 4.35, pz), .075, POST * 1.05, (7, 5, 3)[lod], caps='b')
    belly = ((-.62, .62), (-.34, .76), (0, .81), (.34, .76), (.62, .62)) if lod == 0 else ((-.62, .62), (0, .8), (.62, .62))
    red, skin = rgb(0x8c2f25), rgb(0xd9c7a0)
    for (a, p), (b, q) in zip(belly, belly[1:]):
        m.rod((px + a, hub, pz), (px + b, hub, pz), p, red * (1.08 if abs(a + b) < .5 else .95), n, r2=q, caps='')
    for s in (-1, 1):
        x = px + s * .62
        m.rod((x, hub, pz), (x + s * .03, hub, pz), .62, GOLD * .85, n, caps='')
        m.face([(x + s * .03, hub + .62 * math.sin(a), pz + .62 * math.cos(a)) for a in (math.tau * i / n for i in range(n))], GOLD * .8, (s, 0, 0))
        m.face([(x + s * .036, hub + .53 * math.sin(a), pz + .53 * math.cos(a)) for a in (math.tau * i / n for i in range(n))], skin, (s, 0, 0), ao=.5)
        if lod == 0:                          # 鼓面中間的圓紋、邊上一圈鼓釘
            m.face([(x + s * .042, hub + .17 * math.cos(a), pz + .17 * math.sin(a)) for a in (math.tau * i / 8 for i in range(8))], red * 1.1, (s, 0, 0), ao=0)
            for i in range(12):
                a = math.tau * (i + .5) / 12
                stud(m, (x + s * .03, hub + .575 * math.cos(a), pz + .575 * math.sin(a)), (s, 0, 0), .04, GOLD * 1.1, 4)
    if lod < 2:                               # 頂上的羽葆：一圈垂下來的流蘇和銅頂
        k, w = (10, 6)[lod], .52
        rim = [v3(px + w * math.cos(a), 4.02, pz + w * math.sin(a)) for a in (math.tau * i / k for i in range(k))]
        for i in range(k):
            a, b = rim[i], rim[(i + 1) % k]
            out, d = (a + b) / 2 - v3(px, 4.02, pz), v3(0, -.3 - .1 * (i % 2), 0)
            m.face([a, b, v3(px, 4.24, pz)], red * 1.15, out + v3(0, 1, 0), ao=.3)
            m.face([a, b, b + d, a + d], GOLD * (.95 if i % 2 else .8), out, ao=.3)
            m.face([a, b, b + d, a + d], red * .7, -out, ao=.3)
            m.face([a, b, v3(px, 4.2, pz)], red * .6, v3(0, -1, 0), ao=.3)
        m.rod((px, 4.35, pz), (px, 4.52, pz), .1, GOLD, (6, 4)[lod], r2=.02, caps='a')
    # ---- 插旗的石座
    fx, fz = 1.25, 1.25
    m.box((fx - .3, .98, fz - .3), (fx + .3, 1.45, fz + .3), STONE * .95, 'y', taper=(.05, .05))
    m.face([(fx + .1 * math.cos(a), 1.454, fz + .1 * math.sin(a)) for a in (math.tau * i / 6 for i in range(6))], DARK, (0, 1, 0), ao=0)
    return m
