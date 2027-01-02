"""戰場的石頭：大石、岩壁、碎石坡。

每一塊都是平面切出來的實心塊（field_core.solid），稜邊削掉一小條、顏色淺一點，像風化過；
裂縫是真的把石頭切成兩塊、中間留一道縫。擋路的範圍在 Core/Rocks.cs，水平方向自動縮放到剛好貼著它。
"""
import math
import random

import numpy as np

from field_core import Mesh, chamfer, match, rgb, shade, smooth, solid, unit, v3

STONE, MOSS = rgb(0x8b857c), rgb(0x7f8a5c)
LONG = (.25, 0, 0, .25, 1.75, .85, 1.6)          # Core/Rocks.cs 的 Long、Thick
THICK = (.95, .75, .9, .95, 1.4, 1.42, 1.48)


def put(m, planes, kept, at=(0, 0, 0), tint=1., moss=1., size=1., spin=0., drop=-.3, warm=0.):
    """把一塊石頭放進去。kept 是原來的面有幾個，後面的是削出來的稜。drop 以下、朝下的面不做。"""
    c, s = math.cos(spin), math.sin(spin)
    turn = np.array([(c, 0, s), (0, 1, 0), (-s, 0, c)])
    for k, (pts, (n, _)) in enumerate(zip(solid(planes), planes)):
        if len(pts) < 3:
            continue
        n = turn @ n
        q = [turn @ (p * size) + np.asarray(at, float) for p in pts]
        if n[1] < -.93 or max(p[1] for p in q) < drop:
            continue
        edge = k >= kept
        tone = .9 + n[1] * .17 + math.sin(n[0] * 9 + n[2] * 7) * .05 + (.1 if edge else 0)
        col = STONE * np.array((1 + warm, 1, 1 - warm)) * tone * tint
        col = col + (MOSS * tone * tint - col) * smooth(.45, 1., n[1]) * .5 * moss * (0 if edge else 1)
        m.poly(q, col, n)


def lump(r, semi, n, base=-.4, low=.86):
    """橢球外面貼一圈平面。semi 是三個半徑；頂上一定有一個斜斜的大面。"""
    semi, planes, used = np.asarray(semi, float), [], []
    def add(d, k):
        planes.append((d, np.linalg.norm(semi * d) * k))
        used.append(d)
    add(unit((r.uniform(-.25, .25), 1, r.uniform(-.25, .25))), .9)
    tries = 0
    while len(planes) < n and tries < 4000:
        tries += 1
        y, a = r.uniform(-.25, .92), r.uniform(0, math.tau)
        q = math.sqrt(1 - y * y)
        d = unit(v3(math.cos(a) * q, y, math.sin(a) * q))
        if all(d @ o < .80 for o in used):
            add(d, r.uniform(low, 1.))
    for k in range(4):      # 保底：方向不夠平均時也圍得起來
        a = k * math.pi / 2 + .4
        planes.append((v3(math.cos(a), 0, math.sin(a)), np.linalg.norm(semi * v3(math.cos(a), 0, math.sin(a)))))
    planes.append((v3(0, -1, 0), -base))
    return planes


def cut(planes, n, d, gap):
    """沿一個平面裂成兩塊，中間留 gap 寬。"""
    n = unit(n)
    return planes + [(n, d - gap / 2)], planes + [(-n, -d - gap / 2)]


def fit(meshes, kind, sink, high, want=.12):
    """高度統一成 high；水平方向縮放，讓露出地面的部分最多超出擋路的範圍 want 公尺（大小 1.6 時，和測試同一把尺）。"""
    size = 1.6
    def most(m, k):
        p = np.array(m.P).reshape(-1, 3)
        p = p[p[:, 1] * size >= sink * size + .3] * size
        x = np.maximum(np.abs(p[:, 0] * k) - LONG[kind] * size, 0)
        return np.hypot(x, p[:, 2] * k).max() - THICK[kind] * size
    for m in meshes:
        k = high / max(p[:, 1].max() for p in m.P)
        for p in m.P:
            p[:, 1] *= np.where(p[:, 1] > 0, k, 1)
    lo, hi = .5, 1.6
    for _ in range(30):      # 遠近用同一個比例，換級時才不會忽大忽小
        k = (lo + hi) / 2
        lo, hi = (k, hi) if max(most(m, k) for m in meshes) < want else (lo, k)
    for m in meshes:
        for p in m.P:
            p[:, 0] *= lo
            p[:, 2] *= lo
    return meshes


def paired(lods):
    near, far = lods
    return [near, match(near, far)]


def rock(v):
    """0 扁石、1 立石、2 圓石、3 一堆。"""
    def make(far):
        m = Mesh(v)
        def boulder(seed, at, semi, faces, splits, spin=0., tint=1., wide=.035):
            r = random.Random(seed)
            base = lump(r, semi, faces, base=-.4 - at[1])
            if far:
                return put(m, base, len(base), at, tint, spin=spin)
            parts = [base]
            for n, d, gap in splits:
                big = max(range(len(parts)), key=lambda i: sum(len(f) for f in solid(parts[i])))
                parts[big:big + 1] = cut(parts[big], n, d, gap)
            for i, q in enumerate(parts):
                jog = v3(r.uniform(-.02, .02), -.045 * i, r.uniform(-.02, .02)) if i else v3(0, 0, 0)
                put(m, chamfer(q, lambda mid, n: wide * r.uniform(.6, 1.5), where=lambda mid, n: mid[1] > -.1 and n[1] > -.4), len(q), np.add(at, jog), tint * (1 - .03 * i), spin=spin)
        if v == 0:
            boulder(5, (0, 0, 0), (1.2, .54, .95), 15, [((1, .25, .35), .28, .035), ((-.3, .1, 1), -.18, .03)])
        elif v == 1:
            boulder(14, (0, 0, 0), (.74, 1.4, .7), 14, [((.3, 1, .25), .78, .03), ((1, -.18, -.4), .12, .03)])
        elif v == 2:
            boulder(23, (0, 0, 0), (.95, .78, .9), 18, [((.9, .35, .5), .34, .04)], wide=.045)
        else:
            boulder(31, (-.1, 0, -.1), (.88, .66, .78), 15, [((1, .3, .2), .1, .035), ((-.2, .5, 1), .2, .03)])
            boulder(34, (.92, -.06, .34), (.42, .40, .46), 9, [], tint=1.05)
            boulder(37, (-.5, -.06, .78), (.38, .34, .36), 9, [], tint=.94)
            boulder(41, (.42, -.08, .82), (.24, .24, .22), 8, [], tint=1.02)
            if not far:
                boulder(43, (.98, -.1, -.34), (.18, .2, .2), 8, [], tint=.97)
        return m
    return paired(shade(m, .08) for m in fit([make(False), make(True)], v, .15 / 1.6, (.55, 1.28, .74, .64)[v]))


def pebble(r, s, high, sides, base=-.12):
    """小石頭：一個斜的頂、幾個往裡倒的側面。"""
    planes = [(v3(0, -1, 0), -base)]
    n = unit((r.uniform(-.35, .35), 1, r.uniform(-.35, .35)))
    planes.append((n, high * n[1] * .86))
    turn = r.uniform(0, 6)
    for k in range(sides):
        a = turn + k * math.tau / sides + r.uniform(-.25, .25)
        n = unit((math.cos(a), r.uniform(.15, .6), math.sin(a)))
        planes.append((n, s * r.uniform(.72, 1.) * math.hypot(n[0] * 1.2, n[2])))
    return planes


# 每根岩柱：中心 x、半寬、頂多高、正面多靠前
PILLARS = (
    ((-2.35, .72, 1.05, .78), (-1.25, .8, 1.62, 1.02), (.1, .86, 1.95, .8), (1.4, .78, 1.5, 1.04), (2.45, .6, 1.02, .72)),
    ((-1.3, .62, 1.55, .92), (-.3, .68, 2.75, .8), (.72, .6, 2.2, 1.04), (1.5, .55, 1.3, .74)),
    ((-2.3, .74, 1.2, 1.0), (-1.05, .82, 1.5, .78), (.25, .78, 1.72, 1.04), (1.45, .76, 1.95, .8), (2.45, .56, 1.45, .6)),
)
DIP = (.05, -.07, .30)


def crag(v):
    """岩壁露頭：幾根高低不一的岩柱，中間是一路裂到底的節理；岩層線橫貫每一根，同一個方向斜。腳下有崩下來的碎石。
    0 寬、1 高、2 斜。正面朝 +z，背面埋進山坡；地面大約在 y = .6。"""
    def make(far):
        m, r = Mesh(70 + v), random.Random(70 + v)
        bed = unit((-DIP[v], 1, .10))
        beds, y = [], .3
        while y < 3.2:
            beds.append((y, r.random() < .4))
            y += r.uniform(.30, .44) if beds[-1][1] else r.uniform(.44, .74)
        for x, half, top, front in PILLARS[v]:
            c, back = v3(x, top, 0), -1.25
            planes = [(v3(0, -1, 0), 1.1)]      # 插得深，陡坡往下那一側才不會懸空
            n = unit((-DIP[v] + r.uniform(-.12, .12), 1, r.uniform(-.02, .22)))
            planes.append((n, n @ c))
            for side in (-1, 1):
                n = unit((side, r.uniform(.03, .16), r.uniform(-.14, .14)))
                planes.append((n, n @ v3(x + side * half, top * .5, 0)))
            n = unit((r.uniform(-.2, .2), r.uniform(.08, .2), 1))
            planes.append((n, n @ v3(x, top * .5, front)))
            planes.append((unit((0, .12, -1)), 1.25 * .99))
            for side in (-1, 1):      # 正面的兩個角斜切，岩柱才不像方塊
                n = unit((side * r.uniform(.55, 1.1), r.uniform(.0, .3), 1))
                planes.append((n, n @ v3(x + side * half, top * .5, front) - half * r.uniform(.16, .36)))
            n = unit((r.choice((-1, 1)) * r.uniform(.3, .9), 1, r.uniform(.5, 1)))      # 頂上崩掉一角
            planes.append((n, n @ v3(x, top, front) - half * r.uniform(.18, .34)))
            tint = r.uniform(.98, 1.1)
            if far:
                put(m, planes, len(planes), tint=tint, moss=.8, drop=.2)
                continue
            parts, last = [], planes
            for y, soft in beds:
                if not .55 < y + DIP[v] * x < top - .22:
                    continue
                low, last = cut(last, bed, bed[1] * y, 0)
                parts.append(low)
            parts.append(last)
            for i, q in enumerate(parts):
                wide = lambda mid, n: (.075 if n[1] < -.3 else .045) * r.uniform(.6, 1.5)      # 岩層之間的溝是上下兩條斜邊夾出來的
                q2 = chamfer(q, wide, where=lambda mid, n: n[2] > -.1 and mid[1] > .45 and mid[2] > -.5)
                jog = v3(r.uniform(-.03, .03), 0, r.uniform(-.05, .05)) if i else v3(0, 0, 0)
                put(m, q2, len(q), jog, tint * r.uniform(.95, 1.05), moss=.9 if i == len(parts) - 1 else .2, drop=.2)
        wide = max(abs(p[0]) + p[1] for p in PILLARS[v])
        for i in range(5 if far else 15):      # 崩下來的碎石，越靠外越小
            a, s = r.uniform(-1, 1), r.uniform(.24, .36) if i < 5 else r.uniform(.1, .2)
            q = pebble(r, s * 1.15, s * .95, 4 if far else 5, -.5)
            put(m, q, len(q), (a * wide * .84, .4, 1. + r.uniform(-.1, .2) - abs(a) * .3), r.uniform(.95, 1.1), spin=r.uniform(0, 6), drop=.1, moss=.4)
        return m
    return paired(shade(m, .0, near=.45, dim=.5, deep=.3) for m in fit([make(False), make(True)], 4 + v, .6, (1.95, 2.7, 1.98)[v]))


def scree():
    """一片碎石坡，約 4 × 3，很扁。大的滾在下坡（+z）那頭。"""
    r, stones = random.Random(9), []
    while len(stones) < 30:
        big = len(stones) < 8
        a, q = r.uniform(0, math.tau), math.sqrt(r.random()) * .95
        x, z = math.cos(a) * q * 1.95, math.sin(a) * q * 1.45
        if big:
            z = abs(z) * .9 - .25
        s = r.uniform(.26, .38) if big else r.uniform(.1, .2)
        if all(math.hypot(x - o[0], z - o[1]) > (s + o[2]) * .78 for o in stones):
            stones.append((x, z, s, r.random()))
    def make(far):
        m = Mesh(9)
        for i, (x, z, s, seed) in enumerate(stones[:8] + sorted(stones[8:], key=lambda o: -math.hypot(o[0], o[1]))[:3] if far else stones):
            q = random.Random(seed)
            planes = pebble(q, s, .27 if i == 0 else min(.25, s * .8), 4 if far else 5)
            put(m, planes, len(planes), (x, 0, z), q.uniform(.95, 1.12), spin=q.uniform(0, 6), drop=-.05, moss=.5)
        return m
    return paired(shade(make(f), .0, near=.3, dim=.4, deep=.2) for f in (False, True))


def models():
    return {**{f'field-rock{v}': lambda v=v: rock(v) for v in range(4)}, **{f'field-crag{v}': lambda v=v: crag(v) for v in range(3)}, 'field-scree': scree}
