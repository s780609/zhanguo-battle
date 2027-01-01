"""攻城零件：城牆、城門、敵樓、馬道、雲梯、衝車。尺寸照 docs/siege/models.md。

每個零件是一個函式，吃級數（1 到 3，器械沒有）和精細度（0 近、1 中、2 遠），回傳還沒算遮蔽的 Mesh。
PARTS 列出全部零件；finish() 算遮蔽，接縫上的遮蔽一律用城牆的，兩邊才一樣。
"""
import math
import random

import numpy as np

from siege_core import (BEAM, BRONZE, DARK, EARTH, GOLD, HIDE, IRON, PALE, PATH, PLANK, PLASTER, POST, RIDGE, ROPE, STONE, TILE, WOOD, Level, Mesh, band, corners,
                        curb, earth, floor, grid, parapet, shade, unit, v3)

HALF = {'wall': 6.0, 'wallgap': 6.0, 'gate': 10.0, 'tower': 5.0}      # 沿牆方向的半長，也是接縫的位置


def floor_x(lod):
    """走道地面的格線，接縫兩邊要一樣。"""
    return [-2.75, -1.6, 0.0, 1.4, 2.55] if lod < 2 else [-2.75, 2.55]


def crenels(length, first, last, wide=1.2, gap=.8):
    """牆垛和缺口輪流排，兩頭是牆垛。first、last 是兩頭那塊的長度，中間照 1.2／0.8 排，差一點就平均分掉。"""
    n = max(0, round((length - first - last - gap) / (wide + gap)))
    k = (length - first - last) / (n * (wide + gap) + gap)
    out = [('m', first)]
    for _ in range(n):
        out += [('g', gap * k), ('m', wide * k)]
    return out + [('g', gap * k), ('m', last)]


# ---------------------------------------------------------------- 城牆

def wall(n, lod, gap=False):
    lv, m = Level(n), Mesh()
    B, T, H, h = lv.BASE, lv.TOP, lv.H, 6.0
    earth(m, lv, [(B, -h, T, -h), (B, h, T, h)], lod, f'wall{n}o', holes=.72, logs=.08)
    earth(m, lv, [(-B, h, -T, h), (-B, -h, -T, -h)], lod, f'wall{n}i', holes=.6, logs=.05)
    parapet(m, lv, (T, H, -h), (T, H, h), (-1, 0, 0), crenels(12, .6, .6), lod, f'wall{n}', seams=(True, True))
    band(m, (T, H, -h), (T, H, h), (1, 0, 0), lod)
    if gap:                                   # 馬道上來的缺口：矮欄斷開，地面一直鋪到邊
        curb(m, lv, -h, -1.5, -T, -2.7, lod, closed=(False, True))
        curb(m, lv, 1.5, h, -T, -2.7, lod, closed=(True, False))
        m.face([(-T - .04, H, -1.5), (-2.7, H, -1.5), (-2.7, H, 1.5), (-T - .04, H, 1.5)], PATH, (0, 1, 0))
        band(m, (-T, H - .001, -1.5), (-T, H - .001, 1.5), (-1, 0, 0), lod, joists=False)
    else:
        curb(m, lv, -h, h, -T, -2.7, lod)
    floor(m, H, floor_x(lod), grid(-h, h, (6, 3, 1)[lod]), seed=f'wall{n}', seams=(-h, h))
    return m


# ---------------------------------------------------------------- 屋頂和柱子

def tiles(m, eave0, eave1, top0, top1, gap, seed, wide=.19, high=.085):
    """一面屋頂上一條一條的筒瓦，由屋簷往上鋪到屋脊或斜脊。"""
    a, b, t0, t1 = (np.asarray(q, float) for q in (eave0, eave1, top0, top1))
    L = np.linalg.norm(b - a)
    e = (b - a) / L
    n = unit(np.cross(e, (t0 + t1) / 2 - a))
    n = n if n[1] > 0 else -n
    u = np.cross(n, e)
    u = u if u[1] > 0 else -u
    s0, s1, top = (t0 - a) @ e, (t1 - a) @ e, (t0 - a) @ u
    r = random.Random(seed)
    k = max(1, round(L / gap))
    P = lambda s, t, o: a + e * s + u * t + n * o
    end = lambda s: top * (s / s0 if s < s0 else (L - s) / (L - s1) if s > s1 else 1)
    for i in range(k):
        s = (i + .5) * L / k
        if end(s) < .25:
            continue
        c = TILE * r.uniform(.93, 1.08)
        lo, hi, w = c * .74, c * 1.2, wide / 2
        for o in (-w, w):
            m.face([P(s + o, 0, 0), P(s, 0, high), P(s, end(s), high), P(s + o, end(s + o), 0)], [lo, hi, hi, lo], n + e * o / w, ao=0)
        m.face([P(s - w, 0, 0), P(s + w, 0, 0), P(s, 0, high)], c * 1.25, -u, ao=0)


def roof(m, x0, x1, z0, z1, y, ridge0, ridge1, lod, seed, gap=.38, thick=.17, rafters=True, inner=1.6, seamed=False):
    """四坡瓦頂。x0…z1 是簷口的四邊，y 是簷口的高，ridge0、ridge1 是正脊的兩端（沿 z 或沿 x）。inner 是簷口到柱子的距離。"""
    A, B, C, D = v3(x0, y, z0), v3(x1, y, z0), v3(x1, y, z1), v3(x0, y, z1)
    R0, R1 = np.asarray(ridge0, float), np.asarray(ridge1, float)
    if abs(R1[2] - R0[2]) >= abs(R1[0] - R0[0]):      # 正脊沿 z
        slopes = [(B, C, R0, R1, (1, 1, 0)), (D, A, R1, R0, (-1, 1, 0)), (A, B, R0, R0, (0, 1, -1)), (C, D, R1, R1, (0, 1, 1))]
        hips = [(A, R0), (B, R0), (C, R1), (D, R1)]
    else:
        slopes = [(B, C, R1, R1, (1, 1, 0)), (D, A, R0, R0, (-1, 1, 0)), (A, B, R0, R1, (0, 1, -1)), (C, D, R1, R0, (0, 1, 1))]
        hips = [(A, R0), (B, R1), (C, R1), (D, R0)]
    down = v3(0, -thick, 0)
    for i, (a, b, t0, t1, out) in enumerate(slopes):
        top = [a, b, t1] if np.allclose(t0, t1) else [a, b, t1, t0]
        m.face(top, TILE * (.8 if lod < 2 else .95), out, ao=0)
        flat = np.array((out[0], 0, out[2]), float)
        m.face([a, b, b + down, a + down], [WOOD * 1.15] * 4, flat)
        m.face([p + down for p in top], WOOD * .78, (-out[0], -1, -out[2]))
        if lod < 2:
            tiles(m, a, b, t0, t1, gap if lod == 0 else gap * 2.4, f'{seed}-{i}', *((.19, .085) if lod == 0 else (.42, .1)))
        if rafters and lod == 0:              # 屋簷下一根一根的椽子
            e, L = unit(b - a), np.linalg.norm(b - a)
            n = unit(np.cross(e, (t0 + t1) / 2 - a))
            n = n if n[1] > 0 else -n
            u = np.cross(n, e)
            u = u if u[1] > 0 else -u
            k = round(L / .7)
            s0, s1, high = (t0 - a) @ e, (t1 - a) @ e, (t0 - a) @ u
            for j in range(k):
                s = (j + .5) * L / k
                reach = min(inner * 1.25, high * min(s / s0, (L - s) / (L - s1)) * .94)
                p = a + e * s + down - n * .05
                m.beam(p + u * .04, p + u * reach, .1, .11, WOOD * 1.2, up=n, skip='Y', ends=PALE * .85)
    for a, b in hips:
        q = a + (b - a) * .012
        if lod == 2:                          # 遠看是兩片的三角稜
            e, up, sink = np.cross(unit(b - a), (0, 1, 0)) * .2, v3(0, .26, 0), v3(0, -.14, 0)
            for o in (-1, 1):
                m.face([a + e * o + sink, b + e * o + sink, b + up, a + up], RIDGE * 1.1, e * o + up, ao=0)
            m.face([a + e + sink, a - e + sink, a + up], RIDGE, a - b, ao=0)
            continue
        m.beam(q + v3(0, .04, 0), b + v3(0, .01, 0), .24, .34, RIDGE * 1.12, skip='yZ', ao=.3)
        if lod == 0:                          # 簷角翹起來的一小塊
            d = unit((b - a) * (1, 0, 1))
            m.beam(q + v3(0, .19, 0) + d * .02, q + v3(0, .3, 0) + d * .42, .2, .16, RIDGE * 1.2, skip='y', ao=.3)
    d = unit(R1 - R0) if np.linalg.norm(R1 - R0) > .01 else v3(0, 0, 1)
    p, q = R0 - d * .16, R1 + d * .16
    m.beam(p + v3(0, .09, 0), q + v3(0, .09, 0), .32, .5, RIDGE * 1.05, skip='y', ao=.3)
    if lod == 0:
        m.beam(p + v3(0, .37, 0), q + v3(0, .37, 0), .22, .08, RIDGE * 1.3, skip='y', ao=.3)
    horn = [(-.42, .28), (-.42, 0), (.1, 0), (.2, .3), (.24, .62), (.12, .72), (-.06, .5)] if lod == 0 else [(-.35, .3), (-.35, 0), (.12, 0), (.22, .66)]
    for c, o in ((p, -d), (q, d)) if lod < 2 else ():      # 正脊兩頭往外翹的脊飾
        m.prism(horn, .15, RIDGE * 1.15, (o, (0, 1, 0), np.cross(o, (0, 1, 0))), at=c)


def column(m, x, z, y0, y1, lod, r=.17, c=POST, base=True):
    if lod == 0 and base:
        m.box((x - .29, y0 - .02, z - .29), (x + .29, y0 + .11, z + .29), STONE * .95, 'y', taper=(.04, .04))
    m.rod((x, y0, z), (x, y1, z), r * (1, 1, 1.15)[lod], c, (8, 6, 3)[lod], r2=r * (.93, .93, 1.1)[lod], caps='', turn=math.pi / 8, round_=lod == 0, ao=.75)


def frame(m, xs, zs, y0, y1, lod, r=.17, brace=True, bare=(), few=(), rise=.6):
    """一圈柱子和上面的樑。柱子在 xs × zs，x 在 bare 裡的不放石礎，few 裡的遠看時省掉。頂在 y1；遠看不做樑，柱子再高 rise，直接頂到屋頂。"""
    deep = .3
    for x in xs:
        for z in zs:
            if lod == 2:
                if (x, z) not in few:
                    column(m, x, z, y0, y1 + rise, lod, r)
                continue
            column(m, x, z, y0, y1 - .3, lod, r, base=x not in bare)
            if lod == 0:                      # 柱頭：倒梯形的斗，兩邊各伸一段短栱
                m.box((x - .17, y1 - .46, z - .17), (x + .17, y1 - .26, z + .17), BEAM * 1.25, 'Y', taper=(-.09, -.09))
                if brace:
                    for o in (-1, 1):
                        if zs[0] - .01 < z + o * .8 < zs[-1] + .01:
                            m.beam((x, y1 - .55, z + o * .12), (x, y1 - .33, z + o * .8), .12, .17, BEAM * 1.15, skip='z')
    if lod == 2:
        return
    over, c = .38, BEAM * 1.12
    for x in xs:                              # 沿牆的樑，兩頭伸出去一點
        m.beam((x, y1 - .15, zs[0] - over), (x, y1 - .15, zs[-1] + over), .24, deep, c, ends=PALE * .72)
    for z in zs:
        m.beam((xs[0] - over, y1 - .17, z), (xs[-1] + over, y1 - .17, z), .2, deep - .04, c * .94, ends=PALE * .7)
    if lod == 0:                              # 樑柱相接處的銅箍
        for x, o in ((xs[0], -1), (xs[-1], 1)):
            for z in zs:
                m.box((x - .135, y1 - .31, z - .17), (x + .135, y1 + .005, z + .17), BRONZE * 1.05, 'xXyY'.replace('x' if o < 0 else 'X', ''))


# ---------------------------------------------------------------- 城門

DOOR, DOORTOP = 3.2, 4.2      # 門洞的半寬和高


def gate(n, lod):
    lv, m = Level(n), Mesh()
    B, T, H, L = lv.BASE, lv.TOP, lv.H, 10.0
    b0, t0, out, top = 7.9, 7.5, 5.0, 4.0     # 加厚那一段：牆腳和走道處的半長、半厚
    hole, high = DOOR + .3, lv.DOOR           # 夯土上開的洞比門洞大一圈，邊緣由木架蓋住
    for s in (1, -1):                         # 先做外側，再轉半圈做內側
        path = [(s * B, -s * L, s * T, -s * L), (s * B, -s * b0, s * T, -s * t0), (s * out, -s * b0, s * top, -s * t0),
                (s * out, s * b0, s * top, s * t0), (s * B, s * b0, s * T, s * t0), (s * B, s * L, s * T, s * L)]
        path = corners(path) if lod == 0 else path
        at, k = 0.0, None
        for p, q in zip(path, path[1:]):
            if abs(p[1]) > 5 and p[1] * q[1] < 0:
                k = at + abs(p[1]) - hole
            at += math.hypot(q[0] - p[0], q[1] - p[1])
        earth(m, lv, path, lod, f'gate{n}{s}', openings=[(k, k + 2 * hole, high)], holes=.7, logs=.05)
    # ---- 城頭
    parapet(m, lv, (T, H, -L), (T, H, -t0), (-1, 0, 0), [('m', .6), ('g', .8), ('m', 1.1)], lod, f'gate{n}a', seams=(True, False))
    parapet(m, lv, (T, H, t0), (T, H, L), (-1, 0, 0), [('m', 1.1), ('g', .8), ('m', .6)], lod, f'gate{n}b', seams=(False, True))
    for o in (-1, 1):                         # 轉角的一段實牆
        if lod < 2:
            parapet(m, lv, *((T - .5, H, o * t0), (top, H, o * t0))[::-o], (0, 0, -o), [('m', 1.5)], lod, f'gate{n}{o}', closed=(True, True), slit=False)
        else:
            z0, z1 = sorted((o * t0, o * (t0 - .5)))
            m.box((T - .5, H, z0), (top, H + lv.HIGH, z1), PLASTER * .96, 'y')
    parapet(m, lv, (top, H, -t0 + .5), (top, H, t0 - .5), (-1, 0, 0), crenels(2 * t0 - 1, .6, .6), lod, f'gate{n}e')
    for z0, z1 in ((-L, -t0), (t0, L)):
        band(m, (T, H, z0), (T, H, z1), (1, 0, 0), lod)
        curb(m, lv, z0, z1, -T, -2.7, lod)
    band(m, (top, H, -t0), (top, H, t0), (1, 0, 0), lod)
    curb(m, lv, -t0, t0, -top, -top + .3, lod, closed=(lod < 2, lod < 2))
    for o in (-1, 1):
        band(m, (T, H, o * t0), (top + .04, H, o * t0), (0, 0, o), lod, joists=False)
        band(m, (-T, H, o * t0), (-top - .04, H, o * t0), (0, 0, o), lod, joists=False)
        z0, z1 = sorted((o * t0, o * (t0 - .3)))
        m.box((-top, H - .02, z0), (-T + .3, H + lv.LOW, z1), PLASTER * .93, 'yx')
    xs = [-3.75, *floor_x(lod), 3.55]
    cut = [t0 - .25, 6.0, 3.6, 1.2] if lod == 0 else [t0 - .25, 2.6] if lod == 1 else [t0 - .25]
    zs = [-L, *([-8.75] if lod == 0 else []), *[-q for q in cut], *reversed(cut), *([8.75] if lod == 0 else []), L]
    floor(m, H, xs, zs, seed=f'gate{n}', seams=(-L, L), skip=lambda x, z: abs(z) > t0 - .25 and not -2.75 < x < 2.55)
    _passage(m, lv, lod, hole, high)
    # ---- 城樓
    if n == 1:
        for z in (-4.6, 4.6):                 # 兩根旗杆座：石座，中間一個洞
            m.box((3.02, H - .02, z - .3), (3.46, H + .5, z + .3), STONE * .9, 'y', taper=(.05, .05))
            m.rod((3.24, H + .5, z), (3.24, H + .58, z), .13, WOOD, (8, 6, 4)[lod], caps='b')
        rail(m, -3.55, H, -6.6, 6.6, lod)
    else:
        xs, zs = [-3.3, 3.1], [-6.0, -3.6, -1.2, 1.2, 3.6, 6.0]
        y1 = H + 3.45
        frame(m, xs, zs, H, y1, lod, few=[(xs[0], -1.2), (xs[0], 1.2)])
        mid = sum(xs) / 2
        if n == 2:
            roof(m, xs[0] - 1.75, xs[1] + 1.75, zs[0] - 1.55, zs[-1] + 1.55, y1 - .1, (mid, y1 + 2.75, -4.3), (mid, y1 + 2.75, 4.3), lod, f'gate{n}')
        else:
            _second(m, lv, xs, zs, y1, lod, n)
    return m


def _second(m, lv, xs, zs, y1, lod, n):
    """三級城樓的第二層：下面一圈披簷，上面是有欄杆的平座和四坡頂。"""
    i, mid = .85, sum(xs) / 2
    x0, x1, z0, z1 = xs[0] + i, xs[-1] - i, zs[0] + i, zs[-1] - i
    skirt(m, xs[0] - 1.7, xs[-1] + 1.7, zs[0] - 1.5, zs[-1] + 1.5, y1 - .1, x0 - .1, x1 + .1, z0 - .1, z1 + .1, y1 + 1.1, lod, f'gate{n}s')
    base = y1 + 1.25
    m.box((x0 - .75, base - .22, z0 - .75), (x1 + .75, base, z1 + .75), BEAM * 1.05, '')
    inner = [z0 + (z1 - z0) * k / 4 for k in range(5)]
    top = base + 2.75
    frame(m, [x0, x1], inner, base, top, lod, r=.15)
    for a, b in (((x0 - .62, z0 - .62), (x1 + .62, z0 - .62)), ((x1 + .62, z0 - .62), (x1 + .62, z1 + .62)), ((x1 + .62, z1 + .62), (x0 - .62, z1 + .62)), ((x0 - .62, z1 + .62), (x0 - .62, z0 - .62))):
        balustrade(m, a, b, base, lod)
    roof(m, x0 - 1.7, x1 + 1.7, z0 - 1.5, z1 + 1.5, top - .1, (mid, top + 2.5, z0 + 1.6), (mid, top + 2.5, z1 - 1.6), lod, f'gate{n}t')


def _passage(m, lv, lod, hole, high):
    """門洞裡面：兩壁、頂、排叉柱和過樑，兩頭沿著牆面斜靠的門框，中間一道門軸框。"""
    at = lambda y: 5.0 - y / lv.H             # 加厚那一段的牆面在高度 y 的 x
    top, n = high + .1, (6, 3, 1)[lod]
    for o in (-1, 1):
        z = o * hole
        for i in range(n):
            f0, f1 = -1 + 2 * i / n, -1 + 2 * (i + 1) / n
            m.face([(f0 * at(-.1), -.1, z), (f1 * at(-.1), -.1, z), (f1 * (at(top) - .03), top, z), (f0 * (at(top) - .03), top, z)], EARTH * .9, (0, 0, -o))
    for i in range(n):
        f0, f1 = (-1 + 2 * i / n) * (at(top) - .03), (-1 + 2 * (i + 1) / n) * (at(top) - .03)
        m.face([(f0, top, -hole - .3), (f1, top, -hole - .3), (f1, top, hole + .3), (f0, top, hole + .3)], WOOD * .7, (0, -1, 0))
    # 路面：微微墊高，兩邊斜下去
    g, e = .035, 5.9
    xs = [-e, -e + .7, *([-2.6, 0, 2.6] if lod == 0 else [0]), e - .7, e] if lod < 2 else [-e, e]
    for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
        y0, y1 = (-.03 if i == 0 else g, -.03 if i == len(xs) - 2 else g) if lod < 2 else (.01, .01)
        for z0, z1, k in ((-hole, -1.0, .9), (-1.0, 1.0, 1.0), (1.0, hole, .9)) if lod < 2 else ((-hole, hole, .95),):
            m.face([(x0, y0, z0), (x1, y1, z0), (x1, y1, z1), (x0, y0, z1)], PATH * k * .93, (0, 1, 0))
    if lod == 2:
        for o in (-1, 1):                     # 遠看只留門楣和兩邊的門框
            x = o * (at(4.4) + .05)
            m.box((min(x, x - o * .5), DOORTOP, -hole - .4), (max(x, x - o * .5), DOORTOP + .5, hole + .4), BEAM * 1.1)
            for z in (-1, 1):
                m.beam((o * (at(0) - .06), -.1, z * (DOOR + .22)), (o * (at(4.2) - .06), 4.25, z * (DOOR + .22)), .3, .42, POST, up=(0, 0, 1), skip='zZ')
        return
    posts = [-3.9, -2.85, -1.8, -.75, .3, 3.2] if lod == 0 else [-3.2, -1.2, .6, 3.2]
    for o in (-1, 1):
        for x in posts:
            m.box((x - .13, -.1, min(o * (DOOR + .13), o * (hole + .1))), (x + .13, top, max(o * (DOOR + .13), o * (hole + .1))), POST * .92, 'yYz' if o < 0 else 'yYZ')
        # 門軸框：門扇掛在這裡，正好夾出 6.4 寬
        m.box((1.62, -.1, min(o * DOOR, o * (hole + .1))), (2.3, top, max(o * DOOR, o * (hole + .1))), POST * 1.1, 'yYz' if o < 0 else 'yYZ')
        if lod == 0:
            m.box((1.5, 0, min(o * (DOOR + .02), o * hole)), (2.42, .3, max(o * (DOOR + .02), o * hole)), STONE * .85, 'y', taper=(.05, 0))
    m.box((1.62, DOORTOP, -hole - .1), (2.3, top, hole + .1), POST * 1.1, 'YzZ')
    for x in posts + ([1.25] if lod == 0 else []):
        m.box((x - .14, DOORTOP + .04, -hole - .1), (x + .14, top, hole + .1), BEAM, 'YzZ')
    for o in (-1, 1):                         # 兩頭的門框：柱子順著牆面斜靠，上面壓兩道過樑
        for z in (-1, 1):
            m.beam((o * (at(-.1) - .1), -.1, z * (DOOR + .2)), (o * (at(4.3) - .1), 4.3, z * (DOOR + .2)), .34, .4, POST * 1.08, up=(0, 0, 1), skip='zZ')
            if lod == 0:
                m.box((o * 5.0 - .26, -.1, z * (DOOR + .24) - .24), (o * 5.0 + .26, .22, z * (DOOR + .24) + .24), STONE * .95, 'y', taper=(.05, .05))
        x = o * (at(4.4) + .07)
        for y0, y1, w, c in ((DOORTOP, DOORTOP + .4, .55, BEAM * 1.2), (DOORTOP + .4, DOORTOP + .68, .85, BEAM * 1.05)):
            x0, x1 = sorted((x - o * (y0 - DOORTOP) * .1, x - o * .62))
            m.box((x0, y0, -hole - w), (x1, y1, hole + w), c, '' if y0 == DOORTOP else 'x' if o > 0 else 'X', ends=PALE * .72)
        if lod == 0:                          # 門楣上的銅釘
            for z in np.linspace(-hole + .1, hole - .1, 8):
                stud(m, (x, DOORTOP + .2, z), (o, 0, 0), .07)


def stud(m, p, out, r, c=BRONZE, n=6):
    """一顆銅釘：矮矮的角錐。"""
    p, o = np.asarray(p, float), unit(out)
    x = unit(np.cross(o, (0, 1, 0) if abs(o[1]) < .9 else (1, 0, 0)))
    y = np.cross(o, x)
    ring = [p + (x * math.cos(a) + y * math.sin(a)) * r for a in (math.tau * k / n for k in range(n))]
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        m.face([a, b, p + o * r * .75], [c * .8, c * .8, c * 1.35], (a + b) / 2 - p + o, ao=.3)


def rail(m, x, y, z0, z1, lod):
    """一道木欄：柱子和兩根橫木。"""
    n = max(1, round((z1 - z0) / 2.2))
    for i in range(n + 1):
        z = z0 + (z1 - z0) * i / n
        m.box((x - .07, y - .02, z - .07), (x + .07, y + 1.05, z + .07), WOOD * 1.05, 'y')
    for h in (.5, .95):
        m.beam((x, y + h, z0 - .15), (x, y + h, z1 + .15), .09, .1, WOOD * 1.15, ends=PALE * .75)


def balustrade(m, a, b, y, lod):
    """樓上的欄杆。a、b 是 (x, z)。"""
    a, b = v3(a[0], y, a[1]), v3(b[0], y, b[1])
    up = v3(0, 1, 0)
    for h, w in ((.78, .1), (.18, .08)) if lod < 2 else ((.6, .3),):
        m.beam(a + up * h, b + up * h, .08, w, POST * 1.1, skip='zZ')
    if lod == 0:
        n = round(np.linalg.norm(b - a) / 1.3)
        for i in range(n):
            p = a + (b - a) * i / n
            m.box((p[0] - .055, y, p[2] - .055), (p[0] + .055, y + .95, p[2] + .055), POST, 'y')
        for i in range(n):                    # 中間斜交的櫺條
            p, q = a + (b - a) * i / n, a + (b - a) * (i + 1) / n
            m.beam(p + up * .2, q + up * .76, .03, .05, POST * .9, skip='zZ')
            m.beam(p + up * .76, q + up * .2, .03, .05, POST * .9, skip='zZ')


def skirt(m, x0, x1, z0, z1, y, a0, a1, c0, c1, top, lod, seed, thick=.17):
    """一圈披簷：外緣 x0…z1 高 y，內緣 a0…c1 高 top。"""
    o = [v3(x0, y, z0), v3(x1, y, z0), v3(x1, y, z1), v3(x0, y, z1)]
    i = [v3(a0, top, c0), v3(a1, top, c0), v3(a1, top, c1), v3(a0, top, c1)]
    down = v3(0, -thick, 0)
    for k, out in enumerate(((0, 1, -1), (1, 1, 0), (0, 1, 1), (-1, 1, 0))):
        j = (k + 1) % 4
        m.face([o[k], o[j], i[j], i[k]], TILE * (.8 if lod < 2 else .95), out, ao=0)
        m.face([o[k], o[j], o[j] + down, o[k] + down], WOOD * 1.15, (out[0], 0, out[2]))
        m.face([o[k] + down, o[j] + down, i[j] + down, i[k] + down], WOOD * .78, (-out[0], -1, -out[2]))
        if lod < 2:
            tiles(m, o[k], o[j], i[k], i[j], .38 if lod == 0 else .9, f'{seed}{k}', *((.19, .085) if lod == 0 else (.42, .1)))
        m.beam(o[k] + v3(0, .04, 0) + (i[k] - o[k]) * .012, i[k] + v3(0, .01, 0), .22, .32, RIDGE * 1.12, skip='yZ', ao=.3)


# ---------------------------------------------------------------- 敵樓

def tower(n, lod):
    lv, m = Level(n), Mesh()
    B, T, H, L = lv.BASE, lv.TOP, lv.H, 5.0
    b0, t0, far, top = 4.4, 4.0, 7.0, 6.2     # 凸出去那一塊：牆腳和走道處的半寬、最外緣
    path = [(B, -L, T, -L), (B, -b0, T, -t0), (far, -b0, top, -t0), (far, b0, top, t0), (B, b0, T, t0), (B, L, T, L)]
    earth(m, lv, corners(path) if lod == 0 else path, lod, f'tower{n}', holes=.7, logs=.06)
    earth(m, lv, [(-B, L, -T, L), (-B, -L, -T, -L)], lod, f'tower{n}i', holes=.6, logs=.05)
    parapet(m, lv, (T, H, -L), (T, H, -t0), (-1, 0, 0), [('m', 1.0)], lod, f'tower{n}a', seams=(True, False), slit=False)
    parapet(m, lv, (T, H, t0), (T, H, L), (-1, 0, 0), [('m', 1.0)], lod, f'tower{n}b', seams=(False, True), slit=False)
    side = [('m', 1.0), ('g', .8), ('m', top - T - 1.8)] if lod < 2 else [('m', top - T)]
    parapet(m, lv, (T - .5, H, -t0), (top - .5, H, -t0), (0, 0, 1), side, lod, f'tower{n}c', closed=(True, lod == 2))
    parapet(m, lv, (top - .5, H, t0), (T - .5, H, t0), (0, 0, -1), side[::-1], lod, f'tower{n}d', closed=(lod == 2, True))
    parapet(m, lv, (top, H, -t0), (top, H, t0), (-1, 0, 0), crenels(2 * t0, 1.3, 1.3), lod, f'tower{n}e', closed=(True, True))
    for o in (-1, 1):
        z0, z1 = sorted((o * t0, o * L))
        band(m, (T, H, z0), (T, H, z1), (1, 0, 0), lod, joists=False)
        band(m, (T, H, o * t0), (top + .04, H, o * t0), (0, 0, o), lod)
    band(m, (top, H, -t0), (top, H, t0), (1, 0, 0), lod)
    curb(m, lv, -L, L, -T, -2.7, lod)
    xs = [*floor_x(lod), *([4.1] if lod < 2 else []), top - .45]
    zs = [-L, -t0 + .45, -1.2, 1.2, t0 - .45, L] if lod == 0 else [-L, -t0 + .45, t0 - .45, L]
    floor(m, H, xs, zs, seed=f'tower{n}', seams=(-L, L), skip=lambda x, z: x > 2.55 and abs(z) > t0 - .45)
    px, pz = [-2.86, 2.76, 5.42], [-3.2, 0.0, 3.2]
    y1 = H + 3.35
    frame(m, px, pz, H, y1, lod, r=.15, brace=False, bare=px[:2], few=[(px[0], 0.0), (px[1], 0.0)], rise=.28)
    x0, x1, mid = px[0] - 1.25, px[-1] + 1.5, (px[0] + px[-1]) / 2
    if n < 3:
        roof(m, x0, x1, pz[0] - 1.35, pz[-1] + 1.35, y1 - .1, (mid, y1 + 2.45, -1.5), (mid, y1 + 2.45, 1.5), lod, f'tower{n}', inner=1.3)
    else:
        _upper(m, px, pz, x0, x1, y1, lod, n)
    return m


def _upper(m, px, pz, x0, x1, y1, lod, n):
    i, mid = .8, (px[0] + px[-1]) / 2
    a0, a1, c0, c1 = px[0] + i, px[-1] - i, pz[0] + i, pz[-1] - i
    skirt(m, x0, x1, pz[0] - 1.35, pz[-1] + 1.35, y1 - .1, a0 - .1, a1 + .1, c0 - .1, c1 + .1, y1 + 1.0, lod, f'tower{n}s')
    base = y1 + 1.15
    m.box((a0 - .7, base - .22, c0 - .7), (a1 + .7, base, c1 + .7), BEAM * 1.05, '')
    top = base + 2.6
    frame(m, [a0, a1], [c0, 0.0, c1], base, top, lod, r=.14, brace=False)
    e = .58
    for a, b in (((a0 - e, c0 - e), (a1 + e, c0 - e)), ((a1 + e, c0 - e), (a1 + e, c1 + e)), ((a1 + e, c1 + e), (a0 - e, c1 + e)), ((a0 - e, c1 + e), (a0 - e, c0 - e))):
        balustrade(m, a, b, base, lod)
    roof(m, a0 - 1.45, a1 + 1.45, c0 - 1.35, c1 + 1.35, top - .1, (mid, top + 2.2, -1.1), (mid, top + 2.2, 1.1), lod, f'tower{n}t', inner=1.3)


# ---------------------------------------------------------------- 馬道

def ramp(n, lod):
    """貼在城內側的坡道。外面兩面是夯土牆，被坡面斜斜切掉；坡面墊土，釘上防滑的橫木。"""
    lv, m = Level(n), Mesh()
    H, run, end, x0, r = lv.H, 2 * lv.H, 2 * lv.H + 3, -7.0, random.Random(f'ramp{n}')
    earth(m, lv, [(-3.93, end + .1, -2.93, end), (x0 - .1, end + .1, x0, end), (x0 - .1, -.01, x0, -.01)], lod, f'ramp{n}', seams=(False, False), holes=.34, logs=.05, plank=2.2)
    m.clip((0, 1, -.5), 0)
    # ---- 坡面和平臺：靠牆那邊一直填到牆身裡
    inner = lambda z: -4 + min(z / 2, H) / H + .06
    k, w = (8, 4, 1)[lod], .25                # w 是外側矮坎的厚
    zs = [run * i / k for i in range(k + 1)]
    for a, b in zip(zs, zs[1:]):
        q = PATH * (1 + (r.uniform(-.03, .03) if lod == 0 else 0))
        for xa, xb, ca, cb in ((lambda z: x0, lambda z: -5.3, .95, 1.05), (lambda z: -5.3, inner, 1.05, .95)) if lod < 2 else ((lambda z: x0, inner, 1.0, 1.0),):
            m.face([(xa(a), a / 2, a), (xb(a), a / 2, a), (xb(b), b / 2, b), (xa(b), b / 2, b)], [q * ca, q * cb, q * cb, q * ca], (0, 1, 0))
    m.face([(x0, H, run), (-2.96, H, run), (-2.96, H, end), (x0, H, end)], PATH * 1.02, (0, 1, 0))
    if lod == 0:                              # 防滑的橫木：只高出一點點
        u = unit((0, 1, 2))
        for i in range(1, round(run / .95)):
            z = i * .95
            m.beam((x0 + w, z / 2 - .01, z), (inner(z) - .02, z / 2 - .01, z), .1, .075, WOOD * r.uniform(1.0, 1.25), up=np.cross(u, (1, 0, 0)), skip='yzZ')
    # ---- 外側的矮坎，到平臺變成矮欄；往外多凸一點，蓋住夯土的邊
    a, b, up, i = v3(x0 - .13, 0, 0), v3(x0 - .03, H, run), v3(0, .3, 0), v3(x0 + w, 0, 0)
    j = i + (0, H, run)
    for p, c, out in (([a - up * .4, b - up * .4, b + up, a + up], .92, (-1, 0, 0)), ([i, j, j + up, i + up], .92, (1, 0, 0)),
                      ([a + up, b + up, j + up, i + up], 1.03, (0, 1, 0)), ([a - up * .4, i - up * .4, i + up, a + up], .95, (0, 0, -1)),
                      ([b + up * .2, j + up * .2, j + up * 1.67, b + up * 1.67], .95, (0, 0, -1))):
        m.face(p, PLASTER * c, out)
    for lo, hi, skip in (((x0 - .03, H - .17, run), (x0 + w, H + .5, end + .03), 'yz'), ((x0 + w, H - .17, end - .25), (-3.0, H + .5, end + .03), 'yx')):
        m.box(lo, hi, PLASTER * .93, skip)
    if lod < 2:                               # 矮欄頂上的壓木
        m.box((x0 - .055, H + .4, run - .03), (x0 + w + .02, H + .505, end + .055), WOOD * 1.12, '', ends=PALE * .75)
        m.box((x0 + w, H + .4, end - .27), (-3.0, H + .504, end + .055), WOOD * 1.12, 'x')
    return m


# ---------------------------------------------------------------- 門扇

def leaf(lod, worn=False):
    """一扇門。原點在門軸的底，門板往 +z 伸，+x 是朝城外那一面。"""
    m, r = Mesh(), random.Random('leaf')
    W, H, t = 3.2, 4.2, .09                   # 門板半厚
    k = (8, 4, 1)[lod]
    push = [r.uniform(-.012, .012) if lod == 0 else 0 for _ in range(k)]
    for i in range(k):                        # 一塊一塊的厚木板，前後差一點點
        z0, z1, o = W * i / k, W * (i + 1) / k, push[i]
        c = PLANK * r.uniform(.72, .9) if lod < 2 else PLANK * .8
        skip = ('' if i == 0 else 'z') + ('' if i == k - 1 else 'Z')
        m.box((-t + o, 0, z0), (t + o, H, z1), c, skip)
        if lod == 0 and i:                    # 板縫，和兩塊板高低差的那一條側面
            d = o - push[i - 1]
            for x in (t, -t):
                m.face([(x + o, 0, z0), (x + o, H, z0), (x + push[i - 1], H, z0), (x + push[i - 1], 0, z0)], c * .8, (0, 0, -d if x > 0 else d))
            top = max(o, push[i - 1]), min(o, push[i - 1])
            for x, n in ((t + top[0] + .004, 1), (-t + top[1] - .004, -1)):
                m.face([(x, .02, z0 - .012), (x, H - .02, z0 - .012), (x, H - .02, z0 + .012), (x, .02, z0 + .012)], DARK, (n, 0, 0), ao=0)
    bars = (.42, 1.55, 2.7, 3.78)
    for y in bars if lod < 2 else (.9, 3.3):  # 裡面那一面的橫梁
        m.box((-t - .11, y - .13, .1), (-t + .02, y + .13, W - .06), BEAM * 1.2, 'X', ends=PALE * .7)
    if lod == 2:
        for y in (.5, 3.5):
            m.box((t - .02, y, .1), (t + .03, y + .35, W - .05), BRONZE * .8, 'x')
        return m
    for y in (.42, 3.78) if lod == 1 else (.42, 1.55, 2.7, 3.78):      # 外面那一面：銅皮包的橫帶和門釘
        m.box((t - .02, y - .12, .04), (t + .028, y + .12, W - .03), BRONZE * (.72 if y in (1.55, 2.7) else .82), 'x')
    if lod == 0:
        for y in (.42, 1.55, 2.7, 3.78):
            for j in range(7):
                stud(m, (t + .026, y, .3 + j * .435), (1, 0, 0), .07, GOLD)
        p = v3(t, 2.13, W - .45)              # 鋪首：銅牌和門環
        m.box((t - .01, p[1] - .17, p[2] - .15), (t + .05, p[1] + .19, p[2] + .15), GOLD * .9, 'x', taper=(0, .03))
        ring = [p + v3(.075, -.13 + .17 * math.cos(a) - .12, .15 * math.sin(a)) for a in (math.tau * i / 8 for i in range(8))]
        m.sweep(ring, np.cross(ring[2] - ring[0], ring[1] - ring[0]), [(.023, 0), (-.012, .02), (-.012, -.02)], GOLD * 1.1, closed=True, ao=.3)
    m.box((-.1, 0, -.06), (.1, H, .1), BEAM * .95)             # 門軸
    return m


# ---------------------------------------------------------------- 輪子

def wheel(m, x, y, z, r, w, lod, solid=False, turn=0.0, c=WOOD):
    """輪子，軸沿 z。solid 是用厚板拼的實心輪，不然是八根輻條的。"""
    n = (16, 10, 6)[lod]
    ring = lambda q, s: [v3(x + q * math.cos(a), y + q * math.sin(a), z + s) for a in (turn + math.tau * k / n for k in range(n))]
    a0, a1, hw = ring(r, -w / 2), ring(r, w / 2), w / 2
    rim = c * .95
    for i in range(n):
        j = (i + 1) % n
        m.face([a0[i], a0[j], a1[j], a1[i]], rim * .85, a0[i] + a0[j] - 2 * v3(x, y, z - hw))
    if solid or lod == 2:
        for s, ringed in ((-1, a0), (1, a1)):
            m.face(ringed, [c * (1.15 if lod == 2 else 1.25)] * n, (0, 0, s))
        if lod < 2:
            for s in (-1, 1) if lod == 0 else (1 if z > 0 else -1,):      # 兩條橫木把板子夾住
                for o in (-.32, .32):
                    d = unit((math.cos(turn + .5), math.sin(turn + .5), 0))
                    e = np.cross((0, 0, 1), d)
                    p = v3(x, y, z + s * (hw + .02)) + e * o * r * 1.4
                    l = math.sqrt(max(.01, r * r - (o * r * 1.4) ** 2)) * .92
                    m.beam(p - d * l, p + d * l, .05, .13 * r / .6, c * 1.0, up=e, skip='X' if s * np.cross(e, d)[2] < 0 else 'x')
    else:
        q = r * .8
        b0, b1 = ring(q, -w / 2), ring(q, w / 2)
        for i in range(n):
            j = (i + 1) % n
            shade_ = rim * (1.1 if i % 2 else 1.18)
            m.face([a0[i], a0[j], b0[j], b0[i]], shade_, (0, 0, -1))
            m.face([a1[i], a1[j], b1[j], b1[i]], shade_, (0, 0, 1))
            m.face([b0[i], b0[j], b1[j], b1[i]], rim * .8, 2 * v3(x, y, z - hw) - b0[i] - b0[j])
        k = 8 if lod == 0 else 6
        for i in range(k):
            a = turn + math.tau * (i + .5) / k
            d = v3(math.cos(a), math.sin(a), 0)
            m.beam(v3(x, y, z) + d * r * .12, v3(x, y, z) + d * (q + .02), .055 if lod == 0 else .07, .085 if lod == 0 else 0, c * 1.1, up=(0, 0, 1), skip='zZ' if lod == 0 else 'zZxX')
    if lod < 2:
        k = 8 if lod == 0 else 5
        m.rod((x, y, z - hw - .09), (x, y, z + hw + .09), r * .2, c * .9, k)
        for s in (-1, 1) if lod == 0 else ():
            m.rod((x, y, z + s * (hw + .08)), (x, y, z + s * (hw + .13)), r * .13, BRONZE, k, caps='b')


# ---------------------------------------------------------------- 雲梯

def laddercart(lod):
    """雲梯的車。梯子的轉軸在 (1.6, 1.0)；車後有推的橫木和絞盤。"""
    m, r = Mesh(), random.Random('cart')
    for z in (-.8, .8):                       # 兩根大樑
        m.beam((-2.0, .84, z), (2.0, .84, z), .2, .24, BEAM * 1.25, ends=PALE * .8)
    if lod < 2:
        for x in (-1.75, -.55, .6, 1.85) if lod == 0 else (-1.75, 1.85):
            m.beam((x, .76, -1.0), (x, .76, 1.0), .18, .16, BEAM * 1.1, ends=PALE * .75)
    k = (11, 4, 1)[lod]                       # 臺面：木板一塊貼一塊，不留縫
    x0, x1 = -1.9, 1.3
    for i in range(k):
        a, b = x0 + (x1 - x0) * i / k, x0 + (x1 - x0) * (i + 1) / k
        m.box((a, .93, -.94), (b, 1.0, .94), PLANK * r.uniform(.8, 1.12), ('' if i == 0 else 'x') + ('' if i == k - 1 else 'X'), ends=PALE * .8)
    for x in (-1.25, 1.25):                   # 輪軸
        if lod < 2:
            m.rod((x, .56, -1.14), (x, .56, 1.14), .075, WOOD, (6, 4)[lod], caps='')
        if lod < 2:
            for z in (-.8, .8):
                m.box((x - .17, .52, z - .11), (x + .17, .76, z + .11), BEAM, 'Y')
        for z in (-1.1, 1.1):
            wheel(m, x, .56, z, .56, .16, lod, turn=.2 * x)
    for z in (-1, 1):                         # 梯子的轉軸架
        z0, z1 = sorted((z * .93, z * 1.05))
        m.box((1.36, .7, z0), (1.84, 1.2, z1), BEAM * 1.3, taper=(.08, 0))
        if lod == 0:
            stud(m, (1.6, 1.0, z * 1.05), (0, 0, z), .1, BRONZE)
            m.beam((.55, .97, z * .86), (1.42, 1.12, z * .99), .09, .1, WOOD * 1.15)
    m.rod((1.6, 1.0, -1.0), (1.6, 1.0, 1.0), .06, IRON * .9, (8, 6, 4)[lod], caps='')
    # 後面推車的橫木
    for z in (-.72, .72):
        m.beam((-1.72, .86, z), (-2.02, 1.12, z), .1, .12, WOOD * 1.1, skip='z')
    m.rod((-1.98, 1.1, -1.18), (-1.98, 1.1, 1.18), .05, WOOD * 1.3, (7, 5, 4)[lod], ends=PALE * .85)
    if lod < 2:                               # 絞盤：把梯子拉起來的繩子捲在這裡
        for z in (-.62, .62):
            m.box((-1.42, .98, z - .06), (-1.1, 1.38, z + .06), BEAM * 1.2, 'y', taper=(.07, 0))
        m.rod((-1.26, 1.24, -.78), (-1.26, 1.24, .78), .07, WOOD * 1.2, (8, 5)[lod])
        if lod == 0:
            for i in range(6):                # 一圈一圈的繩子
                z = -.36 + i * .125
                m.rod((-1.26, 1.24, z), (-1.26, 1.24, z + .115), .125, ROPE * (1.05 if i % 2 else .92), 8)
            for z in (-.84, .84):             # 十字的搖柄
                for d in ((.26, 0, 0), (0, .26, 0)):
                    m.beam(v3(-1.26, 1.24, z) - d, v3(-1.26, 1.24, z) + d, .05, .05, WOOD * 1.25, up=(0, 0, 1))
        else:
            m.rod((-1.26, 1.24, -.36), (-1.26, 1.24, .36), .125, ROPE, 6)
    # 車頭一塊斜板，擋住推車的人的腳
    k = (5, 2, 1)[lod]
    for i in range(k):
        z0, z1 = -.94 + 1.88 * i / k, -.94 + 1.88 * (i + 1) / k
        c = PLANK * r.uniform(.8, 1.0)
        m.face([(2.14, .42, z0), (2.14, .42, z1), (1.96, .96, z1), (1.96, .96, z0)], c, (1, .3, 0))
        m.face([(2.08, .42, z0), (2.08, .42, z1), (1.9, .96, z1), (1.9, .96, z0)], c * .8, (-1, -.3, 0))
    m.face([(2.14, .42, -.94), (2.14, .42, .94), (2.08, .42, .94), (2.08, .42, -.94)], PLANK * .7, (0, -1, 0))
    m.face([(1.96, .96, -.94), (1.96, .96, .94), (1.9, .96, .94), (1.9, .96, -.94)], PLANK * 1.1, (0, 1, 0))
    for z, o in ((-.94, -1), (.94, 1)):
        m.face([(2.08, .42, z), (2.14, .42, z), (1.96, .96, z), (1.9, .96, z)], PLANK, (0, 0, o))
    return m


LADDER = {1: 6.7, 2: 9.5, 3: 12.2}


def ladder(n, lod):
    """梯子。原點在梯腳的轉軸，往 +y 伸；人爬在 -x 那一面，鉤子往 +x 搭過女牆。"""
    m, L, r = Mesh(), LADDER[n], random.Random(f'ladder{n}')
    k = (3, 1, 1)[lod]
    for z, w, c in ((-.84, .1, 1.2), (.84, .1, 1.2), (0, .08, 1.05)):      # 兩邊的梯柱，中間一根梁
        for i in range(k):                    # 一根長木料，一段一段深淺不同
            y0, y1 = -.12 + (L - .06) * i / k, -.12 + (L - .06) * (i + 1) / k
            q = c * (1 + (r.uniform(-.06, .06) if lod == 0 else 0))
            m.box((-.055, y0, z - w / 2), (.085, y1, z + w / 2), WOOD * q, ('' if i == 0 else 'y') + ('' if i == k - 1 else 'Y'))
    count = int((L - .5) / .4)
    if lod == 2:                              # 遠看只留十片
        for i in range(10):
            y = .5 + i * (L - .9) / 9
            for o in (-1, 1):
                m.face([(0, y - .035, -.84), (0, y - .035, .84), (0, y + .035, .84), (0, y + .035, -.84)], PLANK * 1.15, (o, 0, 0))
    else:
        for i in range(count):
            y = .3 + i * .4
            c = PLANK * r.uniform(1.0, 1.25)
            m.rod((-.05, y, -.93), (-.05, y, .93), .03, c, (5, 3)[lod], ends=PALE, turn=.3)
    for z in (-.84, .84) if lod < 2 else ():  # 頂端的銅鉤：往城裡彎下去，咬住女牆
        arc = [(.015, L - .3), (.03, L - .06), (.09, L), (.17, L - .02), (.215, L - .1), (.22, L - .22)] if lod == 0 else [(.015, L - .3), (.05, L), (.2, L - .05), (.22, L - .22)]
        m.sweep([(*p, z) for p in arc], (0, 0, 1), [(-.035, -.045), (.035, -.045), (.035, .045), (-.035, .045)], BRONZE * .95, sizes=[1 - .55 * i / (len(arc) - 1) for i in range(len(arc))])
        if lod == 0:
            m.box((-.07, L - .42, z - .065), (.1, L - .32, z + .065), BRONZE * .85, '')
    if lod == 0:                              # 接木料的地方用繩子捆起來
        for y in (L * .34, L * .67):
            for z in (-.84, .84, 0):
                m.box((-.072, y - .11, z - .068), (.102, y + .11, z + .068), ROPE * r.uniform(.85, 1.0), '')
    return m


# ---------------------------------------------------------------- 衝車

RIDGE_Y, HANG = 3.0, 1.3      # 掛繩子的脊樑中心高、繩長；撞木中心在 1.7


def ram(lod):
    """衝車：四輪的木架，人字屋頂蒙生牛皮，四面開敞，人在裡面推。"""
    m, r = Mesh(), random.Random('ram')
    for z in (-1.16, 1.16):                   # 兩根長樑
        m.beam((-3.4, .84, z), (3.4, .84, z), .2, .26, BEAM * 1.25, ends=PALE * .8)
    for x in (-3.2, 3.2) if lod < 2 else ():
        m.beam((x, .84, -1.3), (x, .84, 1.3), .2, .2, BEAM * 1.15, ends=PALE * .75)
    posts = (-3.05, -1.02, 1.02, 3.05)
    for x in posts if lod < 2 else (-3.05, 3.05):
        for s in (-1, 1):
            m.beam((x, .84, s * 1.16), (x, 2.16 if lod < 2 else 2.33, s * 1.2), .15, .15, POST * 1.1, up=(1, 0, 0), skip='zZ')
            if lod < 2:                       # 人字架：順著屋頂，低一個手掌，皮塌下去才不會碰到
                m.beam((x, 2.13, s * 1.34), (x, 3.115, s * .04), .12, .14, BEAM * 1.15, skip='' if lod == 0 else 'Z', ends=PALE * .8)
            if lod == 0:                      # 斜撐
                d = 1 if x < 0 else -1
                m.beam((x + d * .06, 1.55, s * 1.18), (x + d * .6, 2.14, s * 1.2), .08, .1, WOOD * 1.1, up=(0, 0, 1), skip='zZ')
        if lod < 2:                           # 兩邊屋架中間拉一根，要高過撞木盪起來的頂
            m.beam((x, 2.58, -.74), (x, 2.58, .74), .1, .13, BEAM * 1.1, ends=PALE * .8)
    if lod < 2:                               # 遠看柱子直接頂到屋頂
        for s in (-1, 1):
            m.beam((-3.35, 2.17, s * 1.2), (3.35, 2.17, s * 1.2), .15, .17, BEAM * 1.25, ends=PALE * .8)
        m.beam((-3.45, RIDGE_Y, 0), (3.45, RIDGE_Y, 0), .18, .22, BEAM * 1.3, ends=PALE * .8)
    for x in (-2.2, 2.2):                     # 輪子和軸；人在兩根軸之間走
        if lod < 2:
            m.rod((x, .62, -1.5), (x, .62, 1.5), .085, WOOD * .95, (6, 4)[lod], caps='')
        for z in (-1.44, 1.44):
            wheel(m, x, .62, z, .62, .2, lod, solid=True, turn=x * .3 + z)
        if lod == 0:
            for z in (-1.16, 1.16):
                m.box((x - .2, .56, z - .11), (x + .2, .74, z + .11), BEAM, 'Y')
    if lod == 0:                              # 裡面推車用的橫桿，架在長樑上面
        for s in (-1, 1):
            for x in (-1.5, 1.5):
                m.rod((x, 1.1, s * .5), (x, 1.1, s * 1.16), .04, WOOD * 1.3, 6, ends=PALE)
            m.beam((-1.9, 1.02, s * 1.16), (1.9, 1.02, s * 1.16), .1, .1, WOOD * 1.1)
    _hides(m, lod, r)
    return m


def _hides(m, lod, r):
    """屋頂的生牛皮：一張壓一張，邊緣不齊，兩根椽子中間微微塌下去。"""
    colours = [HIDE, HIDE * (.62, .55, .5), HIDE * (1.2, 1.2, 1.18), HIDE * (.84, .74, .64), HIDE * (1.04, .98, .9), HIDE * (.5, .44, .4)]
    nx, rows = ((5, 2), (3, 1), (1, 1))[lod]
    gx, gy = ((3, 2), (2, 2), (1, 1))[lod]
    X, top, low = 3.55, v3(0, 3.33, 0), v3(0, 2.1, 1.62)
    n = unit((0, 1.62, 1.23))
    for s in (1, -1):
        flip = np.array((1, 1, s), float)
        last = -1
        for row in reversed(range(rows)):     # 從下面那排先鋪
            for i in range(nx):
                x0, x1 = -X + 2 * X * i / nx, -X + 2 * X * (i + 1) / nx
                over = .1 if lod == 0 else 0
                k = r.choice([q for q in range(len(colours)) if q != last])
                last = k
                c = colours[k] * r.uniform(.93, 1.07) if lod < 2 else HIDE * .85
                f0, f1 = row / rows, (row + 1) / rows + (.06 if row < rows - 1 else 0)
                lift = .012 + (rows - 1 - row) * .035 + (i % 2) * .018 if lod == 0 else .012
                P = {}
                for a in range(gx + 1):
                    for b in range(gy + 1):
                        u, v = a / gx, f0 + (f1 - f0) * b / gy
                        x = x0 - over * (i > 0) + (x1 - x0 + over * ((i > 0) + (i < nx - 1))) * u
                        p = top + (low - top) * v + v3(x, 0, 0)
                        sag = .05 * math.sin(math.pi * u) * math.sin(math.pi * min(1, v * 1.1)) if lod == 0 else 0
                        p = p + n * (lift - sag)
                        if lod < 2 and b == gy and row == rows - 1:      # 垂下來的皮邊，長短不一
                            p = p + v3(0, -r.uniform(.02, .2), r.uniform(.0, .03))
                        P[a, b] = p * flip
                        if lod == 0 and 0 < a < gx and 0 < b < gy:
                            P[a, b] = P[a, b] + n * flip * r.uniform(-.012, .012)
                for a in range(gx):
                    for b in range(gy):
                        q = [P[a, b], P[a + 1, b], P[a + 1, b + 1], P[a, b + 1]]
                        k2 = r.uniform(.94, 1.06) if lod == 0 else 1
                        m.face(q, c * k2, n * flip)
                        m.face([p - n * flip * .03 for p in q], c * k2 * .62, -n * flip)
                # 皮的邊緣：四邊各一條，側面看才有厚度
                rim = [P[a, 0] for a in range(gx + 1)] + [P[gx, b] for b in range(1, gy + 1)] + [P[a, gy] for a in range(gx - 1, -1, -1)] + [P[0, b] for b in range(gy - 1, 0, -1)]
                mid = sum(rim) / len(rim)
                for p, q in zip(rim, rim[1:] + rim[:1]):
                    o = np.cross(q - p, n * flip)
                    o = o if o @ ((p + q) / 2 - mid) > 0 else -o
                    m.face([p, q, q - n * flip * .03, p - n * flip * .03], c * .8, o)
    # 屋脊上壓一條皮，用繩子綁住
    w = (.3, .3, .26)[lod]
    for s in (1, -1):
        d = unit((low - top) * (1, 1, s))
        a, b = v3(-X - .03, 3.43, 0), v3(X + .03, 3.43, 0)
        m.face([a, b, b + d * w, a + d * w], HIDE * .68, n * (1, 1, s))
        m.face([a - v3(0, .1, 0), b - v3(0, .1, 0), b + d * w - v3(0, .03, 0), a + d * w - v3(0, .03, 0)], HIDE * .4, -n * (1, 1, s))
        m.face([a + d * w, b + d * w, b + d * w - v3(0, .03, 0), a + d * w - v3(0, .03, 0)], HIDE * .55, (0, -.2, s))
        for x, o in ((a, -1), (b, 1)):
            m.face([x, x + d * w, x + d * w - v3(0, .03, 0), x - v3(0, .1, 0)], HIDE * .6, (o, 0, 0))
    if lod == 0:
        for i in range(8):
            x = -3.1 + 6.2 * i / 7
            for s in (1, -1):
                d = unit((low - top) * (1, 1, s))
                p = v3(x, 3.44, 0)
                m.beam(p, p + d * .42 + n * (1, 1, s) * .02, .05, .05, ROPE, up=n * (1, 1, s), skip='y')


def ramlog(lod):
    """撞木：一整根原木，前頭包銅。原點在中間，也就是繩子吊著的地方。"""
    m, r = Mesh(), random.Random('log')
    n = (12, 8, 5)[lod]
    k = (4, 1, 1)[lod]
    a, b = -3.72, 3.1
    dirs = [v3(0, math.cos(t), math.sin(t)) for t in (math.tau * i / n for i in range(n))]
    bark = [r.uniform(.88, 1.14) for _ in range(n)]
    for j in range(k):
        x0, x1 = a + (b - a) * j / k, a + (b - a) * (j + 1) / k
        for i in range(n):
            p, q = dirs[i], dirs[(i + 1) % n]
            rad = lambda x: .25 - .012 * (b - x) / (b - a)
            c = PLANK * .98 * bark[i] * (1 + (r.uniform(-.05, .05) if lod == 0 else 0))
            m.face([v3(x0, 0, 0) + p * rad(x0), v3(x1, 0, 0) + p * rad(x1), v3(x1, 0, 0) + q * rad(x1), v3(x0, 0, 0) + q * rad(x0)], c, p + q)
    m.face([v3(a, 0, 0) + p * .238 for p in dirs], PALE * .8, (-1, 0, 0))
    # 銅頭：套筒、一道粗箍、鈍的錐頭
    prof = [(3.02, .25), (3.02, .285), (3.3, .285), (3.3, .31), (3.42, .31), (3.42, .28), (3.62, .24), (3.75, .13)] if lod == 0 else [(3.05, .25), (3.05, .29), (3.45, .29), (3.75, .13)] if lod == 1 else [(3.05, .24), (3.05, .28), (3.5, .28), (3.75, .14)]
    for (x0, r0), (x1, r1) in zip(prof, prof[1:]):
        for i in range(n):
            p, q = dirs[i], dirs[(i + 1) % n]
            c = BRONZE * (1.12 if (r0, r1) == (.31, .31) else 1.0) * (1.05 if i % 2 else .97)
            m.face([v3(x0, 0, 0) + p * r0, v3(x1, 0, 0) + p * r1, v3(x1, 0, 0) + q * r1, v3(x0, 0, 0) + q * r0], c, (p + q) * (1, 1, 1) + v3((r0 - r1) / max(abs(x1 - x0), .02) * 2, 0, 0))
    m.face([v3(prof[-1][0], 0, 0) + p * prof[-1][1] for p in dirs], BRONZE * 1.25, (1, 0, 0))
    if lod < 2:
        for x in (-1.9, 1.9):                 # 吊繩繞過木頭的地方
            m.rod((x - .09, 0, 0), (x + .09, 0, 0), .272, ROPE * .95, n if lod == 0 else 6, turn=0)
        for x in (-3.4, 0) if lod == 0 else ():
            m.rod((x - .05, 0, 0), (x + .05, 0, 0), .262, BRONZE * .85, n)
        for x in (-2.7, -.95, .95, 2.6):      # 給人握的橫木
            m.rod((x, .02, -.62), (x, .02, .62), .035, WOOD * 1.35, (6, 4)[lod], ends=PALE)
    return m


def ramrope(lod):
    """吊撞木的繩子：上端繞在脊樑上（原點），兩股往下，兜住撞木。"""
    m = Mesh()
    n, w = (6, 3, 3)[lod], (.036, .04, .045)[lod]
    half = [(.13, .1), (-.06, .125), (-HANG + .05, .29), (-HANG - .17, .235), (-HANG - .295, .09)] if lod < 2 else [(.1, 0), (-HANG + .02, .29), (-HANG - .28, 0)]
    loop = half + [(y, -z) for y, z in reversed(half) if z]
    m.sweep([(0, y, z) for y, z in loop], (1, 0, 0), [(w * math.cos(a), w * math.sin(a)) for a in (math.tau * (i + .5) / n for i in range(n))], ROPE, closed=True)
    return m


# ---------------------------------------------------------------- 全部

def _level(f, **kw):
    return {n: (lambda lod, n=n: f(n, lod, **kw)) for n in (1, 2, 3)}


PARTS = {}
for _k, _f in (('wall', _level(wall)), ('wallgap', _level(wall, gap=True)), ('gate', _level(gate)), ('tower', _level(tower)), ('ramp', _level(ramp)), ('ladder', _level(ladder))):
    for _n, _g in _f.items():
        PARTS[f'{_k}{_n}'] = _g
PARTS.update(leaf=leaf, laddercart=laddercart, ram=ram, ramlog=ramlog, ramrope=ramrope)
SCALE = {**{k: 8.0 for k in PARTS if k[:-1] in (*HALF, 'ramp')}, **{k: 4.0 for k in PARTS if k.startswith('ladder')}, 'leaf': 2.0, 'ram': 2.0, 'ramlog': 2.0, 'ramrope': 1.0, 'laddercart': 1.0}


def shifted(m, z):
    return m.triangles()[0] + np.array((0, 0, z))


def finish(name, lod):
    """算好遮蔽的零件。接縫上的點一律用「牆接牆」算出來的值。"""
    kind, level = (name[:-1], name[-1]) if name[-1].isdigit() else (name, '')
    m = PARTS[name](lod)
    if kind in HALF:
        half = HALF[kind]
        seam = _seam(level, lod)
        plain = PARTS['wall' + level](lod)
        near = [shifted(plain, half + 6), shifted(plain, -half - 6)]
        return shade(m, near, fixed=lambda p, n: seam.get(_key(p, n)) if abs(abs(p[2]) - half) < 1e-6 else None)
    if kind == 'ramp':                        # 旁邊是城牆
        plain = PARTS['wall' + level](lod)
        return shade(m, [shifted(plain, z) for z in (-6, 6, 18, 30)][:3 if level != '3' else 4])
    if kind in ('ladder', 'ramlog', 'ramrope', 'leaf'):
        return shade(m, ground=False, deep=.2)
    return shade(m, deep=.36)


_SEAMS = {}


def _key(p, n):
    axis = int(np.argmax(np.abs(n)))
    return round(p[0], 3), round(p[1], 3), axis, n[axis] > 0


def _seam(level, lod):
    """接縫上每一點的遮蔽：三段牆排在一起，量中間那段的一端。"""
    if (level, lod) not in _SEAMS:
        m = PARTS['wall' + level](lod)
        got = {}

        before = [f.c.copy() for f in m.faces]
        shade(m, [shifted(m, 12), shifted(m, -12)])
        for c, f in zip(before, m.faces):
            for q, a, b in zip(f.p, c, f.c):
                if abs(q[2] + 6) < 1e-6:
                    got.setdefault(_key(q, f.n[0]), []).append(float(np.mean(b / np.maximum(a, 1e-6))))
        _SEAMS[level, lod] = {k: sum(v) / len(v) for k, v in got.items()}
    return _SEAMS[level, lod]
