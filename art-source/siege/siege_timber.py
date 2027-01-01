"""屋頂、柱樑、欄杆：城樓、敵樓、民居、官署共用的木造部分。"""
import math
import random

import numpy as np

from siege_core import BEAM, BRONZE, EARTH, PALE, POST, RIDGE, ROPE, STONE, THATCH, TILE, WOOD, unit, v3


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


def roof(m, x0, x1, z0, z1, y, ridge0, ridge1, lod, seed, gap=.38, thick=.17, rafter=.7, inner=1.6):
    """四坡瓦頂。x0…z1 是簷口的四邊，y 是簷口的高，ridge0、ridge1 是正脊的兩端（沿 z 或沿 x）。
    gap 是瓦壟的間距，rafter 是椽子的間距，inner 是簷口到柱子的距離。"""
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
        if lod < 2:
            m.face([p + down for p in top], WOOD * .78, (-out[0], -1, -out[2]))
            tiles(m, a, b, t0, t1, gap if lod == 0 else gap * 2.4, f'{seed}-{i}', *((.19, .085) if lod == 0 else (.42, .1)))
        if lod == 0:                          # 屋簷下一根一根的椽子
            e, L = unit(b - a), np.linalg.norm(b - a)
            n = unit(np.cross(e, (t0 + t1) / 2 - a))
            n = n if n[1] > 0 else -n
            u = np.cross(n, e)
            u = u if u[1] > 0 else -u
            k = round(L / rafter)
            s0, s1, high = (t0 - a) @ e, (t1 - a) @ e, (t0 - a) @ u
            for j in range(k):
                s = (j + .5) * L / k
                reach = min(inner * 1.25, high * min(s / s0, (L - s) / (L - s1)) * .94)
                p = a + e * s + down - n * .05
                m.beam(p + u * .04, p + u * reach, .1, .11, WOOD * 1.2, up=n, skip='Y', ends=PALE * .85)
    if lod == 2:                              # 遠看底下一整片平的，不照著坡面
        m.face([p + down for p in (A, B, C, D)], WOOD * .78, (0, -1, 0))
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


def gable(m, x0, x1, z0, z1, y, top, lod, seed, gap=.42, thick=.16, rafter=1.5, inner=.8):
    """兩坡瓦頂，正脊沿 z，兩頭是山面。y 是簷口的高，top 是脊線的高。"""
    mid, down = (x0 + x1) / 2, v3(0, -thick, 0)
    for i, (x, o) in enumerate(((x0, -1), (x1, 1))):
        a, b, t0, t1 = v3(x, y, z0), v3(x, y, z1), v3(mid, top, z0), v3(mid, top, z1)
        m.face([a, b, t1, t0], TILE * (.8 if lod < 2 else .95), (o, 1, 0), ao=0)
        m.face([a, b, b + down, a + down], WOOD * 1.15, (o, 0, 0))
        m.face([a + down, b + down, t1 + down, t0 + down], WOOD * .78, (-o, -1, 0))
        for p, q, s in ((a, t0, -1), (b, t1, 1)):      # 搏風板
            m.face([p, q, q + down, p + down], WOOD * 1.2, (0, 0, s))
            if lod < 2:                       # 垂脊
                n = v3(0, .05, -s * .16)
                m.beam(p + n + (q - p) * .02, q + n, .24, .26, RIDGE * 1.1, skip='yZ', ao=.3)
        if lod < 2:
            tiles(m, a + (0, 0, .25), b - (0, 0, .25), t0 + (0, 0, .25), t1 - (0, 0, .25), gap if lod == 0 else gap * 2.6, f'{seed}-{i}', *((.2, .085) if lod == 0 else (.46, .1)))
        if lod == 0:
            u, k = unit(t0 - a), round((z1 - z0) / rafter)
            n = np.cross(u, (0, 0, 1)) * (1 if np.cross(u, (0, 0, 1))[1] > 0 else -1)
            for j in range(k):
                p = a + v3(0, 0, (j + .5) * (z1 - z0) / k) + down - n * .05
                m.beam(p + u * .04, p + u * inner, .1, .11, WOOD * 1.2, up=n, skip='YZ', ends=PALE * .85)
    p, q = v3(mid, top + .08, z0 - .04), v3(mid, top + .08, z1 + .04)
    m.beam(p, q, .3, .42, RIDGE * 1.05, skip='y', ao=.3)
    for c, o in ((p, v3(0, 0, -1)), (q, v3(0, 0, 1))) if lod == 0 else ():
        m.prism([(-.4, .2), (-.02, .1), (.03, .34), (-.1, .4)], .12, RIDGE * 1.15, (o, (0, 1, 0), np.cross(o, (0, 1, 0))), at=c)


def courses(m, p, n, rows, lod, seed, thick=.28, lift=.06, wrap=False, ends=(False, False)):
    """茅草頂的一面：草一排壓一排，每排下緣翹起 lift，參差不齊。p(u, t) 是坡面上的點，u 左右 0 到 1，t 由簷口 0 到頂 1。
    厚薄高低都只往上下挪，相鄰兩面在斜脊上的點才會一樣，不會有縫。wrap：繞一圈的圓頂；ends：左右哪一邊是山面，要封起來。"""
    r, up, rag = random.Random(f'{seed}'), v3(0, 1, 0), (.045, .03, 0)[lod]
    rows, n = (rows, max(1, rows // 2), 1)[lod], (n, max(3 if wrap else 1, round(n / 2)), 6 if wrap else 1)[lod]

    def line(f):
        q = [f(i) for i in range(n if wrap else n + 1)]
        return q + q[:1] if wrap else q

    inner = lambda i: wrap or 0 < i < n
    edge = [line(lambda i, k=k: p(i / n, k / rows + (r.uniform(-rag, rag) if inner(i) and k < rows else 0))) for k in range(rows + 1)]
    thin = [thick + (r.uniform(-.06, .05) if lod < 2 and inner(i) else 0) for i in range(n)]
    low = [q - up * thin[i % n if wrap else min(i, n - 1)] if inner(i) else q - up * thick for i, q in enumerate(edge[0])]
    outs = []
    for i in range(n):
        u = (i + .5) / n
        o = np.cross(p(u + .01, .4) - p(u - .01, .4), p(u, .5) - p(u, .4))
        outs.append(unit(o if o[1] > 0 else -o))
    for k in range(rows):
        a, b = [q + up * lift for q in edge[k]], edge[k + 1]
        for i in range(n):
            o, c = outs[i], THATCH * (r.uniform(.9, 1.08) if lod < 2 else 1)
            flat = (o[0], 0, o[2])
            m.face([a[i], a[i + 1], b[i + 1], b[i]], [c * 1.06, c * 1.06, c * .84, c * .84], o, ao=.4)
            if k == 0:                        # 簷口：剪齊的草根
                m.face([a[i], a[i + 1], low[i + 1], low[i]], [c * .86, c * .86, c * .6, c * .6], flat, ao=.6)
            else:
                m.face([a[i], a[i + 1], edge[k][i + 1], edge[k][i]], c * .66, flat, ao=0)
        for on, i, s in ((ends[0], 0, -1), (ends[1], n, 1)):
            if on:
                m.face([a[i], b[i], b[i] - up * thick, edge[k][i] - up * thick], THATCH * .7, (edge[0][-1] - edge[0][0]) * s, ao=.6)
    if wrap:
        for i in range(n):
            m.face([low[i], low[i + 1], edge[-1][i + 1] - up * thick, edge[-1][i] - up * thick], THATCH * .45, -outs[i])
    else:
        m.strip(low, [edge[-1][0] - up * thick, edge[-1][-1] - up * thick], THATCH * .45, -outs[0])


def hay(m, x0, x1, z0, z1, y, ridge0, ridge1, lod, seed, wide=1.5, rows=4, thick=.28, rafter=1.3, inner=1.2):
    """四坡茅草頂。x0…z1 是簷口的四邊，y 是簷口的高，ridge0、ridge1 是正脊的兩端（沿 z 或沿 x）。wide 是一叢草的寬。"""
    A, B, C, D = v3(x0, y, z0), v3(x1, y, z0), v3(x1, y, z1), v3(x0, y, z1)
    R0, R1 = np.asarray(ridge0, float), np.asarray(ridge1, float)
    along = abs(R1[2] - R0[2]) >= abs(R1[0] - R0[0])      # 正脊沿 z
    slopes = [(B, C, R0, R1), (D, A, R1, R0), (A, B, R0, R0), (C, D, R1, R1)] if along else [(B, C, R1, R1), (D, A, R0, R0), (A, B, R0, R1), (C, D, R1, R0)]
    for i, (a, b, t0, t1) in enumerate(slopes):
        L = np.linalg.norm(b - a)
        courses(m, lambda u, t, a=a, b=b, t0=t0, t1=t1: (a + (t0 - a) * t) * (1 - u) + (b + (t1 - b) * t) * u, max(2, round(L / wide)), rows, lod, f'{seed}-{i}', thick)
        if lod == 0:                          # 屋簷下的椽子：細的圓木
            e, k = unit(b - a), round(L / rafter)
            n = unit(np.cross(e, (t0 + t1) / 2 - a))
            n = n if n[1] > 0 else -n
            u = np.cross(n, e)
            u = u if u[1] > 0 else -u
            s0, s1, high = (t0 - a) @ e, (t1 - a) @ e, (t0 - a) @ u
            for j in range(k):
                s = (j + .5) * L / k
                reach = min(inner * 1.25, high * min(s / max(s0, .01), (L - s) / max(L - s1, .01)) * .94)
                q = a + e * s - v3(0, thick, 0) - n * .03
                m.rod(q + u * .1, q + u * max(.3, reach), .045, WOOD * 1.25, 4, ends=PALE * .85, caps='a')
    # 脊上壓一捲草，用木叉夾住
    d, side = unit(R1 - R0), unit(np.cross((0, 1, 0), R1 - R0))
    half, mid = np.linalg.norm(R1 - R0) / 2, (R0 + R1) / 2
    w = .34
    m.prism([(-w, -.16), (-w * .62, .09), (0, .17), (w * .62, .09), (w, -.16)] if lod == 0 else [(-w, -.14), (0, .16), (w, -.14)], half + .2, THATCH * .74, (side, (0, 1, 0), d), at=mid, ao=.4)
    if lod == 0:
        k = max(2, round(half * 2 / 1.1))
        for i in range(k):
            c = mid + d * ((i + .5) / k * 2 - 1) * half
            for s in (-1, 1):
                m.beam(c + side * s * .52 - v3(0, .2, 0) + d * .05 * s, c - side * s * .12 + v3(0, .3, 0) + d * .05 * s, .055, .055, WOOD * 1.15, up=d, ends=PALE * .9)


def mud(m, x0, x1, z0, z1, y0, y1, lod, seed, lean=.06, rows=7, segs=2, color=EARTH, foot=-.6):
    """夯土的方塊：四面牆一層一層深淺不同，往上微微收。y0 是地面的話往下多伸到 foot。頂不做。"""
    r = random.Random(f'{seed}')
    rows, segs = (rows, max(1, rows // 2), 1)[lod], (segs, 1, 1)[lod]
    cut = np.cumsum([r.uniform(.7, 1.3) for _ in range(rows)])
    cut = [0.0, *(cut / cut[-1])]
    tone = [r.uniform(-.035, .035) if lod < 2 else 0 for _ in range(rows)]

    def ring(f, h):
        k = lean * f
        return [v3(x1 - k, h, z0 + k), v3(x1 - k, h, z1 - k), v3(x0 + k, h, z1 - k), v3(x0 + k, h, z0 + k)]

    for i in range(rows):
        low = ring(cut[i], y0 + (y1 - y0) * cut[i] if i else min(y0, foot) if y0 < .01 else y0)
        high = ring(cut[i + 1], y0 + (y1 - y0) * cut[i + 1])
        for k, o in enumerate(((1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1))):
            j = (k + 1) % 4
            for s in range(segs):
                u, w = s / segs, (s + 1) / segs
                c = color * (.91 + .09 * cut[i + 1] + tone[i]) * (1 + (r.uniform(-.014, .014) if lod == 0 else 0))
                m.face([low[k] * (1 - u) + low[j] * u, low[k] * (1 - w) + low[j] * w, high[k] * (1 - w) + high[j] * w, high[k] * (1 - u) + high[j] * u],
                       [c * (.9 if i == 0 else .98)] * 2 + [c * 1.01] * 2, o)


def door(m, x, y, z, w, h, lod, leaves=1):
    """朝 +x 的牆上一道木門：門板、門框、門檻，都貼在牆面（x）外面。"""
    n = (4 * leaves, 2, 1)[lod]
    for i in range(n):
        z0, z1 = z - w / 2 + w * i / n, z - w / 2 + w * (i + 1) / n
        m.face([(x + .03, y, z0), (x + .03, y, z1), (x + .03, y + h, z1), (x + .03, y + h, z0)], WOOD * (.92 if i % 2 else 1.06), (1, 0, 0))
    if lod == 2:
        return
    for s in (-1, 1):
        a, b = sorted((z + s * w / 2, z + s * (w / 2 + .13)))
        m.box((x - .04, y, a), (x + .09, y + h, b), POST * .9, 'xyY')
    m.box((x - .04, y + h, z - w / 2 - .2), (x + .12, y + h + .16, z + w / 2 + .2), BEAM * 1.15, 'x')
    if lod == 0:
        m.box((x - .04, y - .02, z - w / 2 - .13), (x + .14, y + .1, z + w / 2 + .13), BEAM * .95, 'xy')
        for s in (-1, 1) if leaves == 2 else (1,):
            stud(m, (x + .03, y + h * .48, z + s * (.1 if leaves == 2 else w * .36)), (1, 0, 0), .05)


def window(m, x, y, z, w, h, lod, bars=5):
    """朝 +x 的牆上一扇直櫺窗。"""
    m.face([(x + .012, y, z - w / 2), (x + .012, y, z + w / 2), (x + .012, y + h, z + w / 2), (x + .012, y + h, z - w / 2)], WOOD * .36, (1, 0, 0), ao=0)
    if lod == 2:
        return
    for y0, y1 in ((y - .09, y), (y + h, y + h + .1))[lod:]:
        m.box((x - .03, y0, z - w / 2 - .1), (x + .07, y1, z + w / 2 + .1), BEAM * 1.15, 'x')
    for i in range(bars if lod == 0 else 2):
        if lod == 0:
            c = z - w / 2 + w * (i + .5) / bars
            m.box((x, y, c - .03), (x + .05, y + h, c + .03), WOOD * 1.15, 'xyY')
        else:                                 # 中距離每兩根併成一條，平的就好
            c, k = z + w * (i - .5) * .46, w * .1
            m.face([(x + .03, y, c - k), (x + .03, y, c + k), (x + .03, y + h, c + k), (x + .03, y + h, c - k)], WOOD * .95, (1, 0, 0), ao=.5)


def skirt(m, x0, x1, z0, z1, y, a0, a1, c0, c1, top, lod, seed, thick=.17, wide=.5):
    """一圈披簷：外緣 x0…z1 高 y，內緣 a0…c1 高 top。中間的洞由上面那層的樓板蓋住。"""
    o = [v3(x0, y, z0), v3(x1, y, z0), v3(x1, y, z1), v3(x0, y, z1)]
    i = [v3(a0, top, c0), v3(a1, top, c0), v3(a1, top, c1), v3(a0, top, c1)]
    down = v3(0, -thick, 0)
    for k, out in enumerate(((0, 1, -1), (1, 1, 0), (0, 1, 1), (-1, 1, 0))):
        j = (k + 1) % 4
        m.face([o[k], o[j], i[j], i[k]], TILE * (.8 if lod < 2 else .95), out, ao=0)
        if lod < 2:
            m.face([o[k], o[j], o[j] + down, o[k] + down], WOOD * 1.15, (out[0], 0, out[2]))
            m.face([o[k] + down, o[j] + down, i[j] + down, i[k] + down], WOOD * .78, (-out[0], -1, -out[2]))
            m.face([i[k], i[j], i[j] + down, i[k] + down], WOOD * .7, (-out[0], 0, -out[2]))
            tiles(m, o[k], o[j], i[k], i[j], wide * (1, 3.2)[lod], f'{seed}{k}', *((.22, .09) if lod == 0 else (.56, .1)))
            m.beam(o[k] + v3(0, .04, 0) + (i[k] - o[k]) * .012, i[k] + v3(0, .01, 0), .22, .32, RIDGE * 1.12, skip='yZ', ao=.3)
    if lod == 2:
        m.face(o, WOOD * .78, (0, -1, 0))


def column(m, x, z, y0, y1, lod, r=.17, c=POST, base=True, sides=(8, 6, 3)):
    if lod == 0 and base:
        m.box((x - .29, y0 - .02, z - .29), (x + .29, y0 + .11, z + .29), STONE * .95, 'y', taper=(.04, .04))
    m.rod((x, y0, z), (x, y1, z), r * (1, 1, 1.15)[lod], c, sides[lod], r2=r * (.93, .93, 1.1)[lod], caps='', turn=math.pi / 8, round_=lod == 0, ao=.75)


def frame(m, xs, zs, y0, y1, lod, r=.17, trim='bh', bare=(), few=(), rise=.6, sides=(8, 6, 3), sparse=()):
    """一圈柱子和上面的樑。柱子在 xs × zs，x 在 bare 裡的不放石礎，few 裡的遠看時省掉，sparse 裡的中距離省掉。頂在 y1；遠看不做樑，柱子再高 rise，直接頂到屋頂。
    trim 是近看的細節：b 柱頭兩邊的短栱，h 樑柱相接處的銅箍。"""
    deep = .3
    for x in xs:
        for z in zs:
            if lod == 2:
                if (x, z) not in few:
                    column(m, x, z, y0, y1 + rise, lod, r, sides=sides)
                continue
            if lod == 1 and (x, z) in sparse:
                continue
            column(m, x, z, y0, y1 - .3, lod, r, base=x not in bare, sides=sides)
            if lod == 0:                      # 柱頭：倒梯形的斗，兩邊各伸一段短栱
                m.box((x - .17, y1 - .46, z - .17), (x + .17, y1 - .26, z + .17), BEAM * 1.25, 'Y', taper=(-.09, -.09))
                if 'b' in trim:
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
    if lod == 0 and 'h' in trim:
        for x, o in ((xs[0], -1), (xs[-1], 1)):
            for z in zs:
                m.box((x - .135, y1 - .31, z - .17), (x + .135, y1 + .005, z + .17), BRONZE * 1.05, 'xXyY'.replace('x' if o < 0 else 'X', ''))


def balcony(m, x0, x1, z0, z1, y, lod):
    """樓上的平座：樓板和一圈欄杆（望柱、扶手，下半截是裙板）。y 是樓板面的高。遠看是一個實心的臺子，高到扶手。"""
    if lod == 2:
        m.box((x0, y - .7, z0), (x1, y + .85, z1), POST * .9, 'y')
        return
    m.box((x0 - .13, y - .22, z0 - .13), (x1 + .13, y, z1 + .13), BEAM * 1.05)
    up, at = v3(0, 1, 0), [v3(x0, y, z0), v3(x1, y, z0), v3(x1, y, z1), v3(x0, y, z1)]
    for a, b in zip(at, at[1:] + at[:1]):
        m.beam(a + up * .8, b + up * .8, .09, .1, POST * 1.15, skip='zZ')
        m.beam(a + up * .22, b + up * .22, .05, .46, POST * .95, skip='zZy')
        if lod == 0:
            n = max(2, round(np.linalg.norm(b - a) / 2))
            for i in range(n):
                p = a + (b - a) * i / n
                m.box((p[0] - .065, y - .01, p[2] - .065), (p[0] + .065, y + .98, p[2] + .065), POST * 1.05, 'y')


def rail(m, x, y, z0, z1, lod):
    """一道木欄：柱子和兩根橫木。"""
    n = max(1, round((z1 - z0) / (2.2, 2.2, 6)[lod]))
    for i in range(n + 1):
        z = z0 + (z1 - z0) * i / n
        m.box((x - .07, y - .02, z - .07), (x + .07, y + 1.05, z + .07), WOOD * 1.05, 'y')
    for h in (.5, .95) if lod < 2 else (.88,):
        m.beam((x, y + h, z0 - .15), (x, y + h, z1 + .15), .09, .1 if lod < 2 else .22, WOOD * 1.15, ends=PALE * .75)


def stud(m, p, out, r, c=BRONZE, n=6):
    """一顆銅釘：矮矮的角錐。"""
    p, o = np.asarray(p, float), unit(out)
    x = unit(np.cross(o, (0, 1, 0) if abs(o[1]) < .9 else (1, 0, 0)))
    y = np.cross(o, x)
    ring = [p + (x * math.cos(a) + y * math.sin(a)) * r for a in (math.tau * k / n for k in range(n))]
    for i in range(n):
        a, b = ring[i], ring[(i + 1) % n]
        m.face([a, b, p + o * r * .75], [c * .8, c * .8, c * 1.35], (a + b) / 2 - p + o, ao=.3)
