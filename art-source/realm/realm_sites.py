"""大地圖的資源地：糧田、鐵山、鹽場、鹽井、馬場、林場，各 0 到 2 級。

一塊 6.4 × 6.4，原點在中心、+z 朝北，屋子都在北邊，鏡頭從南邊看過來才不會擋住。
0 級還沒開發，只有一點痕跡；1、2 級一眼看得出越來越大。遊戲讓每個頂點跟著地面高低走，所以大片的面要切小。
"""
import json
import math
import os
import random

import numpy as np

from realm_core import FOOT, Mesh, ROW, ridge, roof, spin, unit, v3
from realm_parts import STRAW, home, own

with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'horse.json')) as f:
    HORSE = json.load(f)
SKIN = -.25                                     # 貼著地面的東西往地下伸多少
FAR = False                                     # 現在做的是不是遠看用的那一級
FLAT = 4                                        # 貼地的面：不投影子，不然影子會蓋在自己身上


def fold(t):
    """0 到 1 來回摺：貼圖上下接不起來，大片的面用鏡射接。"""
    t = t % 2
    return 2 - t if t > 1 else t


def sheet(m, pts, y, row, tint=1.0, along=None, step=.9, kind=FLAT, sink=.03):
    """一塊凸的平地，切成小格貼圖，邊緣斜著埋進地裡。pts 從上面看順時針（x, z），along 是紋路的方向。"""
    tall = ROW[row][2]
    along = along or (1, 0)
    if FAR and len(pts) > 8:
        pts = pts[::2]
    a = unit(v3(along[0], 0, along[1]))
    b = np.cross(v3(0, 1, 0), a)                                # 紋路橫過去的方向
    P = [v3(x, y, z) for x, z in pts]
    S, T = [float(p @ a) for p in P], [float(p @ b) for p in P]
    deep = min(step, tall)

    def clip(poly, axis, at, keep):
        out = []
        for p, q in zip(poly, poly[1:] + poly[:1]):
            dp, dq = (p @ axis - at) * keep, (q @ axis - at) * keep
            if dp >= 0:
                out.append(p)
            if dp * dq < 0:
                out.append(p + (q - p) * (dp / (dp - dq)))
        return out
    i0, i1 = math.floor(min(S) / step), math.ceil(max(S) / step)
    j0, j1 = math.floor(min(T) / deep), math.ceil(max(T) / deep)
    for i in range(i0, i1):
        for j in range(j0, j1):
            q = P
            for axis, at, keep in ((a, i * step, 1), (a, (i + 1) * step, -1), (b, j * deep, 1), (b, (j + 1) * deep, -1)):
                q = clip(q, axis, at, keep) if q else q
            if len(q) > 2:
                m.face(q, row, tint, uv=[(p @ a + 50, fold(float(p @ b) / tall) if deep == tall else (p @ b - j * deep) / tall) for p in q], kind=kind)
    if sink:
        mid = sum(P) / len(P)
        for p, q in zip(P, P[1:] + P[:1]):
            out = [e + unit(e - mid) * sink + v3(0, SKIN - y, 0) for e in (p, q)]
            m.face([p, out[0], out[1], q], row, tint, uv=[(0, .1), (0, .35), (1e-3 + np.linalg.norm(p - q), .35), (1e-3 + np.linalg.norm(p - q), .1)], kind=kind)


def blob(cx, cz, rx, rz, n, rng, rough=.16):
    """不規則的一圈，從上面看順時針。"""
    out = []
    for i in range(n):
        a, k = -math.tau * (i + rng.uniform(-.2, .2)) / n, 1 - rng.uniform(0, rough)
        out.append((cx + math.cos(a) * rx * k, cz + math.sin(a) * rz * k))
    return hull(out)


def hull(pts):
    pts = sorted(set(pts))
    def half(q):
        out = []
        for p in q:
            while len(out) > 1 and (out[-1][0] - out[-2][0]) * (p[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (p[0] - out[-2][0]) >= 0:
                out.pop()
            out.append(p)
        return out[:-1]
    return half(pts) + half(pts[::-1])


def rod(m, a, b, r, row, n=5, tint=1.0, caps=False, end=None, r1=None, smooth=True):
    """a 到 b 的圓木，紋路順著長的方向。end 是端面的材料（預設年輪）。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d, r1, L = unit(b - a), r if r1 is None else r1, np.linalg.norm(b - a)
    x = unit(np.cross(d, (0, 1, 0) if abs(d[1]) < .9 else (1, 0, 0)))
    y = np.cross(d, x)
    ring = [x * math.cos(math.tau * i / n) + y * math.sin(math.tau * i / n) for i in range(n)]
    off = float(own(a[0], a[2]).random() * 3)
    for i in range(n):
        p, q = ring[i], ring[(i + 1) % n]
        t0, t1 = fold(i * 2 / n), fold((i + 1) * 2 / n)
        m.face([a + p * r, a + q * r, b + q * r1, b + p * r1], row, tint, uv=[(off, t0), (off, t1), (off + L, t1), (off + L, t0)], normals=[p, q, q, p] if smooth else None)
    if caps:
        k = int(off * 10) % 32
        for c, rr, o in ((a, r, ring[::-1]), (b, r1, ring)):
            m.face([c + p * rr for p in o], end or 'END', tint, uv=[((k + .5) * .16 + .066 * math.cos(math.tau * i / n), .5 + .42 * math.sin(math.tau * i / n)) for i in range(n)])


def heap(m, x, z, r, h, row, tint=1.0, n=9, rough=.12, bulge=.58, rings=2, y=0):
    """一堆東西：鹽、炭、礦石、草。"""
    rng, tall = own(x, z), ROW[row][2]
    prof = [(1.12, SKIN), (1, 0), (bulge, .62), (0, 1)] if rings == 2 else [(1.05, SKIN), (.95, 0), (0, 1)]
    wob = [1 + rng.uniform(-rough, rough) for _ in range(n)]
    P = [[v3(x + math.cos(-math.tau * i / n) * r * k * wob[i % n], y + (t if j == 0 else t * h), z + math.sin(-math.tau * i / n) * r * k * wob[i % n]) for i in range(n + 1)] for j, (k, t) in enumerate(prof)]
    arc = [0]
    for j in range(len(prof) - 1):
        arc.append(arc[-1] + np.linalg.norm(P[j + 1][0] - P[j][0]))
    N = lambda i, j: unit(v3(math.cos(-math.tau * i / n) * h, r * (1.5 + .9 * max(0, prof[j][1])), math.sin(-math.tau * i / n) * h))
    for j in range(len(prof) - 1):
        top = j == len(prof) - 2
        for i in range(n):
            q = [P[j][i], P[j][i + 1]] + ([P[j + 1][0]] if top else [P[j + 1][i + 1], P[j + 1][i]])
            nn = [N(i, j), N(i + 1, j)] + ([v3(0, 1, 0)] if top else [N(i + 1, j + 1), N(i, j + 1)])
            s0, s1 = math.tau * r * i / n, math.tau * r * (i + 1) / n
            t0, t1 = min(1, arc[j] / tall), min(1, arc[j + 1] / tall)
            m.face(q, row, tint, normals=nn, uv=[(s0, t0), (s1, t0)] + ([((s0 + s1) / 2, t1)] if top else [(s1, t1), (s0, t1)]))


def silo(m, x, z, r, h, far):
    """圓倉：夯土臺、編竹抹泥的圓牆、一道道篾箍、錐形草頂。"""
    n, tint = (6 if far else 11), own(x, z).choice(STRAW)
    d = [v3(math.cos(math.tau * i / n), 0, math.sin(math.tau * i / n)) for i in range(n + 1)]
    at, up = v3(x, 0, z), lambda y: v3(0, y, 0)
    def band(r0, y0, r1, y1, row, t, v=(0, 1), lean=0.):
        for i in range(n):
            a, b = d[i], d[i + 1]
            m.face([at + b * r0 + up(y0), at + a * r0 + up(y0), at + a * r1 + up(y1), at + b * r1 + up(y1)] if r1 else [at + b * r0 + up(y0), at + a * r0 + up(y0), at + up(y1)], row, t,
                   v=(v[0], v[0], v[1], v[1]) if r1 else (v[0], v[0], v[1]), u=i * .19, normals=[unit(k + up(lean)) for k in ((b, a, a, b) if r1 else (b, a, a + b))])
    band(r * 1.14, FOOT, r * 1.10, .07, 'PAVE', .92, (0, .35))
    if not far:
        band(r * 1.10, .07, r * .98, .0701, 'PAVE', .95, (.4, .5), 5)
    band(r, .07, r * 1.03, h, 'PLASTER', np.array((.98, .93, .84)), (.15, 1))
    if not far:
        for k in (.3, .62, .92):
            band(r * 1.045, .07 + (h - .07) * k - .012, r * 1.045, .07 + (h - .07) * k + .012, 'WOOD', np.array((1.1, .95, .7)), (.3, .6))
    band(r * 1.36, h - .07, r * .62, h + r * .55, 'THATCH', tint, (0, .5), 1.1)
    band(r * .62, h + r * .55, 0, h + r * .95, 'THATCH', tint * 1.03, (.5, .9), 1.6)
    if not far:
        band(r * 1.34, h - .10, r * 1.36, h - .07, 'THATCH', tint * .8, (0, .1))


def shed(m, x, z, w, l, tall, far, rail=False, back=True, turn=0.0):
    """草棚：柱子撐著茅草頂，南邊敞開。"""
    high, at = l * .46, (x, z)
    n = max(1, round(w / .62))
    for i in range(n + 1):
        for s in (-1, 1):
            if far and 0 < i < n:
                continue
            p = spin(v3(x - w / 2 + w * i / n, 0, z + s * l / 2), turn, at)
            rod(m, p + v3(0, FOOT, 0), p + v3(0, tall + .02, 0), .03, 'LOG', 3 if far else 4, .9)
    if back:
        S = lambda px, y, pz: spin(v3(px, y, pz), turn, at)
        x0, x1, zz = x - w / 2, x + w / 2, z + l / 2 - .03
        m.face([S(x1, FOOT, zz), S(x0, FOOT, zz), S(x0, tall, zz), S(x1, tall, zz)], 'MUDWALL', .9, v=(0, 0, 1, 1))
        m.face([S(x0, FOOT, zz + .05), S(x1, FOOT, zz + .05), S(x1, tall, zz + .05), S(x0, tall, zz + .05)], 'MUDWALL', .95, v=(0, 0, 1, 1))
    roof(m, x - w / 2 - .1, x + w / 2 + .1, z - l / 2 - .1, z + l / 2 + .1, tall - .03, high, 0, 'THATCH', own(x, z).choice(STRAW), 'x', .05, 0 if far else 1, turn, at)
    # 屋頂的底面，從南邊低處看得到
    if not far:
        q = [spin(v3(a, tall - .075, b), turn, at) for a, b in ((x - w / 2 - .1, z - l / 2 - .1), (x + w / 2 + .1, z - l / 2 - .1), (x + w / 2 + .1, z + l / 2 + .1), (x - w / 2 - .1, z + l / 2 + .1))]
        m.face(q, 'WOOD', .45, v=(.3, .3, .6, .6))


def nag(m, x, z, turn, coat, far, graze):
    """一匹馬。coat 是毛色，鬃尾和小腿深一點。"""
    h, k = HORSE[('graze' if graze else 'stand') + ('1' if far else '0')], .30
    P = [spin(v3(*p) * k, turn) + v3(x, 0, z) for p in h['v']]
    N = [np.zeros(3) for _ in P]
    for a, b, c in h['t']:
        n = np.cross(P[b] - P[a], P[c] - P[a])
        for i in (a, b, c):
            N[i] += n
    coat = np.array(coat)
    for t, dark in zip(h['t'], h['dark']):
        if far and dark:
            continue
        n = np.cross(P[t[1]] - P[t[0]], P[t[2]] - P[t[0]])
        if np.linalg.norm(n) < 1e-9:
            continue
        nn = [unit(unit(N[i]) + unit(n) * 1.3) for i in t]
        tint = np.array([(coat * .32 if dark else coat * min(1., .42 + P[i][1] / k * .95)) for i in t])
        m.face([P[i] for i in t], 'COAT', tint, normals=nn, uv=[(P[i][0] + P[i][2] + 9, .1 + .8 * min(1, P[i][1] / .55)) for i in t])


def rails(m, pts, far, keep=1.0, rng=None, gate=None, high=.34):
    """木欄：一根根柱子、兩道橫木。pts 是一圈的點。"""
    n = len(pts)
    for i in range(n):
        if rng and rng.random() > keep or i == gate:
            continue
        (x, z), (X, Z) = pts[i], pts[(i + 1) % n]
        if not far:
            rod(m, (x, FOOT, z), (x, high, z), .034, 'LOG', 4, 1.05)
        for y in ((.24,) if far else (.14, .27)):
            rod(m, (x, y, z), (X, y, Z), .02, 'LOG', 3, 1.2)


def plots(m, xs, zs, rng, jitter, fill, bank=.07, lift=.075, far=False):
    """土埂隔開的一格一格。xs、zs 是格線，fill(i, j, 四個角) 鋪裡面。格子歪一點才自然。"""
    nx, nz = len(xs), len(zs)
    g = [[(x + rng.uniform(-jitter, jitter), z + rng.uniform(-jitter, jitter)) for z in zs] for x in xs]
    for i in range(nx - 1):
        for j in range(nz - 1):
            q = [g[i][j], g[i][j + 1], g[i + 1][j + 1], g[i + 1][j]]                # 從上面看順時針
            c = np.mean(q, 0)
            fill(i, j, [tuple(np.array(p) + unit(c - np.array(p)) * bank * .9) for p in q])
    lines = [(g[i][j], g[i + 1][j]) for i in range(nx - 1) for j in range(nz)] + [(g[i][j], g[i][j + 1]) for i in range(nx) for j in range(nz - 1)]
    for a, b in lines:
        a, b = v3(a[0], 0, a[1]), v3(b[0], 0, b[1])
        d, L = unit(b - a), np.linalg.norm(b - a)
        side = np.cross(v3(0, 1, 0), d)
        cut = 1 if far else max(1, round(L / .7))
        for k in range(cut):
            p, q = a + (b - a) * k / cut, a + (b - a) * (k + 1) / cut
            for s in (1, -1):
                lo, hi = side * s * bank * 1.25 + v3(0, -.1, 0), side * s * bank * (0 if far else .3) + v3(0, lift, 0)
                f = [p + lo, q + lo, q + hi, p + hi]
                if s < 0:
                    f = f[::-1]
                f = f if np.cross(f[1] - f[0], f[2] - f[0])[1] > 0 else f[::-1]
                m.face(f, 'EARTH', np.array((.74, .72, .68)), v=[.15 + .25 * (e[1] > 0) for e in f], kind=FLAT)
            if far:
                continue
            f = [p - side * bank * .3, q - side * bank * .3, q + side * bank * .3, p + side * bank * .3]
            f = [e + v3(0, lift, 0) for e in f]
            f = f if np.cross(f[1] - f[0], f[2] - f[0])[1] > 0 else f[::-1]
            m.face(f, 'GRASS', .95, v=[.45 if e is f[0] or e is f[1] else .55 for e in f], kind=FLAT)


def grain(level, far):
    """糧田：土埂隔成一塊塊，屋子和圓倉在北邊。作物的顏色照季節換。"""
    m, rng = Mesh(), random.Random(7 + level)
    if level == 0:
        xs, zs = [-1.5, -.1, 1.4], [-1.1, .1, 1.2]
    elif level == 1:
        xs, zs = [-2.3, -.85, .65, 2.2], [-2.55, -1.35, -.15, 1.05]
    else:
        xs, zs = [-3.05, -1.85, -.6, .65, 1.85, 3.05], [-3.05, -2.0, -.95, .1, 1.15]

    def fill(i, j, q):
        if level == 0:                                             # 荒田：長了草
            return sheet(m, q, .02, 'GRASS', np.array((1.15, 1.25, .85)) * rng.uniform(.85, 1.1), sink=0, step=.9 if far else .7)
        way = (1, 0) if (i * 2 + j) % 3 else (0, 1)
        high = .05 + .012 * ((i + j * 3) % 3)
        sheet(m, q, high, 'CROP0', np.array((1, 1, 1)) * rng.uniform(.86, 1.04) * np.array((rng.uniform(.95, 1.03), 1, rng.uniform(.92, 1.0))), along=way, kind=3, sink=.01, step=2 if far else .9)
    plots(m, xs, zs, rng, .09, fill, far=far)
    if level == 0:
        return m
    sheet(m, blob(0, 2.0 if level == 1 else 2.25, 2.1 if level == 1 else 2.95, .72, 18, rng), .03, 'GRASS', np.array((1.08, 1.0, .9)))      # 曬場
    if level == 1:
        silo(m, .95, 2.0, .30, .46, far)
        silo(m, 1.68, 1.85, .26, .42, far)
        home(m, -1.25, 2.1, .78, .48, far, True, 0, .30)
        home(m, -.35, 2.3, .56, .40, far, True, math.pi / 2, .26)
        heap(m, .35, 1.75, .17, .30, 'THATCH', np.array((.90, .80, .64)), 7, .06, .7)
        return m
    for x, z, r in ((.55, 2.42, .34), (1.35, 2.5, .36), (2.15, 2.4, .34), (1.0, 1.72, .28), (1.8, 1.74, .30)):
        silo(m, x, z, r, r * 1.5, far)
    home(m, -2.25, 2.45, .86, .50, far, True, 0, .32)
    home(m, -1.25, 2.55, .74, .48, far, True, .05, .30)
    home(m, -2.55, 1.72, .42, .58, far, True, 0, .24)
    home(m, -.45, 2.45, .60, .42, far, True, math.pi / 2, .28)
    for x, z, r in ((-1.75, 1.75, .18), (-1.3, 1.68, .15), (-.85, 1.8, .17), (.25, 1.66, .15), (2.75, 1.9, .17)):
        heap(m, x, z, r, r * 1.8, 'THATCH', np.array((.90, .80, .64)), 5 if far else 8, .06, .7)
    return m


RUST, STONE = np.array((1.08, .78, .62)), np.array((1.02, .94, .84))


def crag(m, cx, cz, rx, rz, h, rng, far, rust=.5, tip=(0, 0)):
    """一座露出來的石峰：一層一層的岩壁，凹凸不平，帶鐵鏽色。"""
    n = 9 if far else 17
    prof = [(1.08, SKIN), (1.0, .0), (.93, .30), (.80, .37), (.73, .66), (.56, .74), (.47, .95), (0, 1.0)] if not far else [(1.06, SKIN), (.95, .2), (.76, .64), (.47, .95), (0, 1.0)]
    base = [(rng.uniform(.72, .86) if i % 3 == 0 else rng.uniform(.90, 1.10)) for i in range(n)]      # 三片凸出來、夾一道溝
    P, arc = [], [0]
    for j, (k, t) in enumerate(prof):
        row = []
        for i in range(n):
            a = -math.tau * (i + .25 * math.sin(j * 1.7 + i)) / n
            w = base[i] * (1 + rng.uniform(-.09, .09)) if k else 0
            y = SKIN if j == 0 else h * (t + (rng.uniform(-.06, .06) if 0 < t < 1 else 0))
            row.append(v3(cx + math.cos(a) * rx * k * w + tip[0] * t * (j > 0), y, cz + math.sin(a) * rz * k * w + tip[1] * t * (j > 0)))
        P.append(row + row[:1])
        if j:
            arc.append(arc[-1] + np.linalg.norm(P[j][0] - P[j - 1][0]))
    stain = [[rust * max(0, math.sin(i * 1.3 + cx * 3) * .6 + .6 + rng.uniform(-.3, .3)) for i in range(n)] for _ in prof]
    for s in stain:
        s.append(s[0])
    lo = len(prof)
    N = {}
    for j in range(lo - 1):
        for i in range(n):
            q = [P[j][i], P[j][i + 1], P[j + 1][i + 1], P[j + 1][i]]
            f = np.cross(q[2] - q[0], q[1] - q[3]) * 1.0
            f = f if f @ (sum(q) / 4 - v3(cx, h * .2, cz)) > 0 else -f
            for a, b in ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)):
                N[a, b % n] = N.get((a, b % n), 0) + unit(f)
    tall = ROW['ROCK'][2]
    for j in range(lo - 1):
        for i in range(n):
            ix = [(j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i)]
            s0, s1 = math.tau * rx * i / n, math.tau * rx * (i + 1) / n
            uv = [(s0, fold(arc[j] / tall)), (s1, fold(arc[j] / tall)), (s1, fold(arc[j + 1] / tall)), (s0, fold(arc[j + 1] / tall))]
            for tri in ((0, 1, 2), (0, 2, 3)):
                p = [P[ix[k][0]][ix[k][1]] for k in tri]
                nn = np.cross(p[1] - p[0], p[2] - p[0])
                if np.linalg.norm(nn) < 1e-8:
                    continue
                nn = unit(nn)
                mix = [unit(nn + unit(N[ix[k][0], ix[k][1] % n]) * .45) for k in tri]
                tint = np.array([(STONE + (RUST - STONE) * min(1, stain[ix[k][0]][ix[k][1]])) * (.62 + .46 * min(1, max(0, (base[ix[k][1] % n] - .72) / .3))) for k in tri])
                m.face(p, 'ROCK', tint, normals=mix, uv=[uv[k] for k in tri])


def mine(m, x, z, turn, far, k=1.0):
    """礦口：從山腳挖進去的洞，粗木框撐著，洞裡是黑的。"""
    S = lambda a, y, b: spin(v3(x + a * k, y * k if y > 0 else y, z + b * k), turn, (x, z))
    w, h, d = .27, .56, .34
    dark = .10
    m.face([S(w, FOOT, 0), S(-w, FOOT, 0), S(-w, h, 0), S(w, h, 0)], 'WOOD', dark, v=(.3, .3, .5, .5))
    for s in (-1, 1):
        rod(m, S(s * (w + .05), FOOT, -d), S(s * (w + .02), h + .05, -d), .06 * k, 'LOG', 4 if far else 6, 1.15)
        if not far:
            rod(m, S(s * (w + .05), FOOT, -d * .4), S(s * (w + .02), h + .03, -d * .4), .05 * k, 'LOG', 4, .8)
        a, b = S(s * w, FOOT, -d), S(s * w, FOOT, 0)
        c, e = S(s * w, h, 0), S(s * w, h, -d)
        m.face([a, b, c, e] if s < 0 else [e, c, b, a], 'WOOD', .32, v=(0, 0, 1, 1) if s < 0 else (1, 1, 0, 0))
    rod(m, S(-w - .17, h + .09, -d), S(w + .17, h + .09, -d), .065 * k, 'LOG', 4 if far else 6, 1.2, caps=not far)
    m.face([S(w + .1, h + .1, -d), S(-w - .1, h + .1, -d), S(-w - .1, h + .2, .15), S(w + .1, h + .2, .15)], 'WOOD', .8, v=(0, 0, 1, 1))
    m.face([S(-w, h, -d), S(w, h, -d), S(w, h, 0), S(-w, h, 0)], 'WOOD', .2, v=(.2, .2, .8, .8))


def furnace(m, x, z, far, h=1.0, r=.36):
    """豎爐：夯土的爐身往上收，底下的爐門朝南、火光照出來，旁邊一道上料的土坡和鼓風的皮囊。"""
    n = 5 if far else 10
    at, clay = v3(x, 0, z), np.array((1.0, .88, .78))
    prof = [(1.15, FOOT), (1.05, .0), (.92, h * .42), (.66, h * .82), (.60, h)]
    d = [v3(math.cos(math.tau * (i + .5) / n), 0, math.sin(math.tau * (i + .5) / n)) for i in range(n + 1)]
    for j in range(len(prof) - 1):
        (k0, y0), (k1, y1) = prof[j], prof[j + 1]
        for i in range(n):
            a, b = d[i], d[i + 1]
            soot = lambda y: clay * (1 - .62 * max(0, y / h) ** 2.2)
            m.face([at + b * r * k0 + v3(0, y0, 0), at + a * r * k0 + v3(0, y0, 0), at + a * r * k1 + v3(0, y1, 0), at + b * r * k1 + v3(0, y1, 0)], 'EARTH', np.array([soot(y0), soot(y0), soot(y1), soot(y1)]),
                   v=[max(0, e) / 1.3 for e in (y0, y0, y1, y1)], u=i * .23, normals=[unit(e + v3(0, .3, 0)) for e in (b, a, a, b)])
    top = [at + e * r * .60 + v3(0, h, 0) for e in d[:-1]]
    inner = [at + e * r * .42 + v3(0, h, 0) for e in d[:-1]]
    for i in range(n):
        j = (i + 1) % n
        m.face([top[j], top[i], inner[i], inner[j]], 'EARTH', clay * .42, v=(.3, .3, .4, .4))
    m.face([p - v3(0, .03, 0) for p in inner[::-1]], 'GLOW', .75, v=[.5 + .3 * math.sin(math.tau * i / n) for i in range(n)], kind=2)
    # 爐門
    f, w, t = z - r * 1.12, .12, .25
    m.face([v3(x + w, .0, f), v3(x - w, .0, f), v3(x - w, t, f), v3(x - w * .5, t + .07, f), v3(x + w * .5, t + .07, f), v3(x + w, t, f)], 'GLOW', 1.0, v=(.1, .1, .7, .9, .9, .7), kind=2)
    for s in (-1, 1):
        m.box((x + s * (w + .045) - .045, FOOT, f - .05), (x + s * (w + .045) + .045, t + .04, f + .14), 'EARTH', clay * .62, skip='yZ')
    m.box((x - w - .09, t + .04, f - .05), (x + w + .09, t + .14, f + .16), 'EARTH', clay * .55, skip='Z')
    sheet(m, [(x - .15, f - .42), (x - .17, f - .02), (x + .17, f - .02), (x + .15, f - .42)], .025, 'COAL', np.array((.55, .36, .27)), sink=.02)            # 爐前流出來的渣
    if not far:
        m.face([v3(x + .05, .032, f - .34), v3(x - .05, .032, f - .34), v3(x - .06, .032, f - .03), v3(x + .06, .032, f - .03)][::-1], 'GLOW', .9, v=(.2, .2, .8, .8), kind=2)
        # 鼓風的皮囊和木架
        bx = x + r * 1.05 + .22
        rod(m, (bx + .16, .20, z), (bx - .22, .16, z), .12, 'COAT', 7, np.array((.50, .34, .22)), caps=False, r1=.03)
        m.face([v3(bx + .16, .2 + .12 * math.sin(a), z + .12 * math.cos(a)) for a in [-math.tau * i / 7 for i in range(7)]][::-1], 'WOOD', .9, v=[.5 + .4 * math.sin(math.tau * i / 7) for i in range(7)])
        for s in (-1, 1):
            rod(m, (bx + .1, FOOT, z + s * .14), (bx + .1, .42, z + s * .14), .022, 'LOG', 4, 1.1)
        rod(m, (bx + .1, .42, z - .17), (bx + .1, .42, z + .17), .022, 'LOG', 4, 1.1)


def hill(m, far):
    """鐵山的石頭，三級都一樣：山本來就在那裡。"""
    rng = random.Random(77)
    crag(m, -1.35, 1.75, 1.35, 1.10, 1.95, rng, far, .75, (.1, .25))
    crag(m, .45, 2.15, 1.20, .88, 1.55, rng, far, .55, (-.05, .2))
    crag(m, 1.90, 2.15, 1.05, .85, 1.10, rng, far, .85)
    crag(m, -2.45, .95, .68, .78, .95, rng, far, .5)
    if not far:
        for x, z, r, h in ((-.35, 1.05, .30, .28), (1.15, 1.15, .24, .22), (2.75, 1.15, .30, .34), (-1.75, .30, .22, .2)):
            crag(m, x, z, r, r, h, rng, True, .9)


COAL, ORE = np.array((.26, .25, .25)), np.array((.95, .50, .34))


def iron(level, far):
    """鐵山：鐵鏽色的石山，山腳挖了礦口，前面是豎爐、炭堆、礦堆。"""
    m, rng, n = Mesh(), random.Random(3), 5 if far else 9
    hill(m, far)
    if level == 0:
        heap(m, .3, .55, .32, .16, 'COAL', ORE, n)
        return m
    if level == 1:
        sheet(m, blob(.1, -.55, 2.1, 1.35, 19, rng), .02, 'GRASS', np.array((1.0, .84, .72)))
        mine(m, -.95, .78, 0, far)
        furnace(m, .55, -.55, far)
        home(m, 1.75, .25, .70, .46, far, True, .1, .28)
        for x, z, r, c in ((-.55, -.35, .32, COAL), (-1.15, -.55, .24, COAL), (-.35, -1.15, .26, ORE), (1.55, -.85, .24, ORE)):
            heap(m, x, z, r, r * .72, 'COAL', c, n)
        return m
    sheet(m, blob(0, -1.25, 3.15, 1.95, 21, rng), .02, 'GRASS', np.array((1.0, .84, .72)))
    mine(m, -1.0, .76, 0, far)
    mine(m, .55, 1.30, -.1, far, .9)
    for x in (-1.75, -.25, 1.25):
        furnace(m, x, -1.15, far, 1.12, .40)
    shed(m, 2.35, .25, 1.15, .72, .46, far)
    home(m, -2.55, -.25, .66, .46, far, True, math.pi / 2, .28)
    home(m, 2.65, -1.35, .60, .44, far, True, math.pi / 2, .28)
    for x, z, r, c in ((-.95, -.25, .36, COAL), (-.3, -.1, .28, COAL), (.5, .05, .30, ORE), (1.1, -.15, .24, ORE), (2.2, -2.2, .34, COAL), (1.5, -2.35, .26, COAL), (-2.35, -2.15, .34, ORE), (-1.7, -2.45, .26, ORE), (2.2, .15, .2, COAL)):
        heap(m, x, z, r, r * .72, 'COAL', c, n)
    if not far:
        for i in range(5):                                         # 鑄好的鐵板
            m.box((.15 + i * .012, .02 + i * .035, -2.5), (.6 + i * .012, .05 + i * .035, -2.25), 'COAT', np.array((.36, .33, .32)))
    return m


WHITE = np.array((1., 1., .98))


def boiler(m, x, z, w, far):
    """煮鹽的棚子：一排灶朝南，火光從灶口出來，灶上是盛滿鹽水的盆。"""
    shed(m, x, z, w, .86, .56, far)
    m.box((x - w / 2 + .12, FOOT, z - .22), (x + w / 2 - .12, .20, z + .12), 'EARTH', np.array((.86, .74, .64)))
    n = max(1, round(w / .5))
    for i in range(n):
        c = x - w / 2 + .12 + (w - .24) * (i + .5) / n
        m.face([v3(c + .07, .01, z - .224), v3(c - .07, .01, z - .224), v3(c - .05, .13, z - .224), v3(c + .05, .13, z - .224)], 'GLOW', 1.0, v=(.1, .1, .8, .8), kind=2)
        if not far:
            r = [v3(c + .15 * math.cos(math.tau * k / 8), 0, z - .05 + .13 * math.sin(math.tau * k / 8)) for k in range(8)]
            for k in range(8):
                a, b = r[k], r[(k + 1) % 8]
                m.face([b + v3(0, .2, 0), a + v3(0, .2, 0), a + v3(0, .25, 0), b + v3(0, .25, 0)], 'COAT', np.array((.34, .30, .28)), v=(.2, .2, .8, .8))
            m.face([p + v3(0, .245, 0) for p in r[::-1]], 'BRINE', 1.05, v=[.5 + .2 * math.sin(k) for k in range(8)])


def pans(m, xs, zs, far, seed):
    """鹽池：有的還是水、有的結晶了、有的等著收。"""
    rng = random.Random(seed)
    look = {}

    def fill(i, j, q):
        k = (i * 2 + j * 3 + seed) % 5
        row, tint = ('BRINE', np.array((.96, 1.0, 1.0))) if k in (0, 2) else ('BRINE', np.array((.84, .97, .94))) if k == 4 else ('SALT', np.array((.84, .83, .80)) * rng.uniform(.90, 1.0))
        sheet(m, q, .022, row, tint, sink=0, step=2 if far else .9)
        look[i, j] = k
        if k == 3 and not far:                                     # 耙成一小堆一小堆
            (a, b), (c, d) = np.min(q, 0), np.max(q, 0)
            for u in (.3, .7):
                for v in (.3, .7):
                    heap(m, a + (c - a) * u, b + (d - b) * v, .10, .10, 'SALT', WHITE, 5, .1, .6, 1)
    plots(m, xs, zs, rng, .06, fill, bank=.06, lift=.085, far=far)


def salt(level, far):
    """鹽場：海邊湖邊的鹽池，土埂隔開，旁邊堆著白白的鹽，棚子裡煮鹽。"""
    m, rng, n = Mesh(), random.Random(9), 6 if far else 11
    if level == 0:                                                  # 鹽鹼地：地上泛白
        for x, z, a, b in ((-.75, .35, 1.15, .75), (.95, -.5, .85, .6), (.45, 1.15, .6, .42), (-1.3, -.95, .5, .34)):
            sheet(m, blob(x, z, a, b, 17, rng, .3), .025, 'BRINE', np.array((1.0, .98, .93)))
        return m
    if level == 1:
        pans(m, [-2.1, -.7, .7, 2.1], [-2.1, -.95, .2], far, 1)
        sheet(m, blob(.1, 1.2, 2.2, .85, 18, rng), .025, 'GRASS', np.array((1.12, 1.08, 1.02)))
        boiler(m, -.95, 1.35, 1.25, far)
        for x, z, r in ((.45, 1.0, .32), (1.1, 1.15, .36), (1.7, .95, .26), (.85, 1.65, .28)):
            heap(m, x, z, r, r * .95, 'SALT', WHITE, n, .05)
        return m
    pans(m, [-3.1, -1.85, -.62, .62, 1.85, 3.1], [-3.1, -2.08, -1.05, -.02, 1.0], far, 2)
    sheet(m, blob(0, 2.1, 3.1, .98, 20, rng), .025, 'GRASS', np.array((1.12, 1.08, 1.02)))
    boiler(m, -1.95, 2.25, 1.75, far)
    boiler(m, .05, 2.45, 1.25, far)
    home(m, 2.45, 2.55, .74, .46, far, True, 0, .30)
    for x, z, r in ((.75, 1.55, .34), (1.45, 1.6, .42), (2.2, 1.55, .36), (1.25, 2.3, .38), (2.85, 1.85, .26), (-.55, 1.5, .28), (.15, 1.6, .24)):
        heap(m, x, z, r, r * .95, 'SALT', WHITE, n, .05)
    return m


def derrick(m, x, z, h, far):
    """鹽井的井架：四根斜柱、幾道橫木，頂上一個滑輪，繩子往下吊進井裡。"""
    w, t, n = .42, .10, 3 if far else 5
    legs = [(v3(x + a * w, FOOT, z + b * w), v3(x + a * t, h, z + b * t)) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for a, b in legs:
        rod(m, a, b, .042, 'LOG', n, 1.15, r1=.03)
    levels = (.34, .58, .80)
    for k in levels if not far else levels[:2]:
        q = [a + (b - a) * ((k * h - FOOT) / (h - FOOT)) for a, b in legs]
        for i in range(4):
            rod(m, q[i], q[(i + 1) % 4], .022, 'LOG', 3, 1.2)
    if not far:
        for lo, hi in ((.02, .34), (.34, .58)):
            for i in range(4):
                (a, b), (c, d) = legs[i], legs[(i + 1) % 4]
                f = lambda p, q, k: p + (q - p) * ((k * h - FOOT) / (h - FOOT))
                rod(m, f(a, b, lo), f(c, d, hi), .015, 'LOG', 3, 1.1)
    rod(m, (x - .17, h, z), (x + .17, h, z), .035, 'LOG', n, 1.1, caps=not far)
    rod(m, (x, h - .03, z - .03), (x, h - .03, z + .03), .10, 'WOOD', 6 if far else 9, 1.1, caps=True, end='WOOD', smooth=False)
    rod(m, (x, .1, z), (x, h, z), .010, 'LOG', 3, 1.3)
    k = 6 if far else 9                                              # 井欄
    d = [v3(math.cos(math.tau * i / k), 0, math.sin(math.tau * i / k)) for i in range(k + 1)]
    for i in range(k):
        a, b, c = d[i], d[i + 1], v3(x, 0, z)
        m.face([c + b * .24 + v3(0, FOOT, 0), c + a * .24 + v3(0, FOOT, 0), c + a * .22 + v3(0, .15, 0), c + b * .22 + v3(0, .15, 0)], 'PAVE', .9, v=(0, 0, .4, .4), u=i * .17)
    m.face([v3(x, .12, z) + e * .22 for e in d[:-1]][::-1], 'WOOD', .10, v=[.5 + .2 * math.sin(i) for i in range(k)])


def vat(m, x, z, r, h, far):
    n = 6 if far else 9
    rod(m, (x, FOOT, z), (x, h, z), r, 'WOOD', n, 1.05)
    m.face([v3(x + r * .98 * math.cos(-math.tau * i / n), h - .01, z + r * .98 * math.sin(-math.tau * i / n)) for i in range(n)], 'BRINE', .95, v=[.5 + .25 * math.sin(math.tau * i / n) for i in range(n)])


def pipe(m, a, b, far):
    """竹管把鹵水引到灶上，一根根叉柱撐著。"""
    a, b = np.array(a, float), np.array(b, float)
    rod(m, a, b, .026, 'COAT', 3 if far else 5, np.array((.66, .70, .40)))
    if not far:
        for k in (.2, .5, .8):
            p = a + (b - a) * k
            rod(m, (p[0], FOOT, p[2]), p, .016, 'LOG', 3, 1.1)


def well(level, far):
    """鹽井（蜀地）：井架高高立著，鹵水順著竹管流到棚子裡煮。"""
    m, rng, n = Mesh(), random.Random(21), 6 if far else 11
    if level == 0:                                                  # 一口滲鹽的泉
        sheet(m, blob(0, 0, 1.45, 1.05, 18, rng, .25), .015, 'GRASS', np.array((1.08, 1.05, 1.0)))
        sheet(m, blob(.1, -.05, .8, .55, 16, rng, .25), .03, 'BRINE', np.array((1.0, .99, .95)))
        for x, z, r in ((.95, .3, .2), (-.85, .35, .17), (-.5, -.65, .14)):
            crag(m, x, z, r, r, r * .9, rng, True, .1)
        return m
    if level == 1:
        sheet(m, blob(0, -.1, 2.35, 1.9, 19, rng), .02, 'GRASS', np.array((1.10, 1.0, .9)))
        derrick(m, -1.05, -.35, 1.9, far)
        vat(m, -.2, -.15, .20, .26, far)
        pipe(m, (-.2, .34, -.1), (.55, .30, .55), far)
        boiler(m, .85, .75, 1.25, far)
        for x, z, r in ((.75, -.55, .30), (1.35, -.35, .34), (1.1, -1.0, .22)):
            heap(m, x, z, r, r * .95, 'SALT', WHITE, n, .05)
        home(m, -.85, 1.15, .68, .44, far, True, 0, .28)
        return m
    sheet(m, blob(0, -.1, 3.15, 3.0, 22, rng), .02, 'GRASS', np.array((1.10, 1.0, .9)))
    for x, z, h in ((-1.95, -1.05, 2.3), (-.15, -1.65, 2.05), (1.75, -1.2, 2.3)):
        derrick(m, x, z, h, far)
        vat(m, x + .62, z + .35, .20, .26, far)
        pipe(m, (x + .62, .36, z + .4), (x * .8 + .2, .30, 1.0), far)
    boiler(m, -1.45, 1.35, 1.75, far)
    boiler(m, .95, 1.35, 1.75, far)
    home(m, -1.9, 2.5, .74, .46, far, True, 0, .30)
    home(m, -.8, 2.55, .62, .44, far, True, 0, .28)
    home(m, 1.25, 2.5, .80, .48, far, False, 0, .32)
    for x, z, r in ((-.95, .15, .34), (-.3, .0, .40), (.45, .1, .36), (1.15, .0, .30), (2.45, .35, .32), (2.55, 1.15, .26), (-2.6, .35, .28)):
        heap(m, x, z, r, r * .95, 'SALT', WHITE, n, .05)
    return m


COATS = [(.56, .30, .17), (.27, .20, .17), (.74, .46, .24), (.94, .89, .80), (.42, .24, .15), (.66, .36, .20)]


def ring(cx, cz, rx, rz, n, rng=None):
    return [(cx + math.cos(math.tau * i / n)  * rx * (1 + .1 * abs(math.sin(math.tau * 2 * i / n))), cz + math.sin(math.tau * i / n) * rz * (1 + .1 * abs(math.sin(math.tau * 2 * i / n)))) for i in range(n)]


def horse(level, far):
    """馬場：木欄圍著吃草的馬，北邊是長長的馬廄和草垛。"""
    m, rng = Mesh(), random.Random(15)
    if level == 0:
        sheet(m, blob(0, 0, 1.9, 1.35, 19, rng), .012, 'GRASS', np.array((.92, 1.0, .86)))
        rails(m, ring(0, 0, 1.75, 1.25, 12), far, .42, random.Random(4))
        return m
    if level == 1:
        pens, herd = [(0, -.75, 2.35, 1.55, 18)], 4
    else:
        pens, herd = [(-1.62, -1.05, 1.42, 1.80, 15), (1.62, -1.05, 1.42, 1.80, 15)], 4
    c = 0
    for cx, cz, rx, rz, n in pens:
        sheet(m, blob(cx, cz, rx * 1.02, rz * 1.02, 19, rng, .08), .012, 'GRASS', np.array((.98, 1.0, .88)))
        n = n * 2 // 3 if far else n
        rails(m, ring(cx, cz, rx, rz, n), far, gate=n // 4)
        for i in range(herd):
            a = math.tau * (i + .3 * rng.random()) / herd + .6
            nag(m, cx + math.cos(a) * rx * .52, cz + math.sin(a) * rz * .55, rng.uniform(0, math.tau), COATS[c % 6], far, c % 3 != 1)
            c += 1
        if not far:
            m.box((cx - .32, -.2, cz - .08), (cx + .32, .12, cz + .10), 'WOOD', .95, top='BRINE')                # 水槽
    if level == 1:
        sheet(m, blob(-.1, 1.7, 2.3, .72, 18, rng), .02, 'GRASS', np.array((1.1, 1.0, .9)))
        shed(m, -.75, 1.8, 2.2, .72, .50, far)
        for x, z, r in ((1.0, 1.75, .30), (1.65, 1.6, .25)):
            heap(m, x, z, r, r * 1.5, 'THATCH', np.array((.90, .80, .64)), 5 if far else 9, .05, .72)
        return m
    sheet(m, blob(0, 2.1, 3.1, .95, 20, rng), .02, 'GRASS', np.array((1.1, 1.0, .9)))
    shed(m, -1.55, 2.3, 2.6, .78, .52, far)
    shed(m, 1.45, 2.3, 2.3, .78, .52, far)
    home(m, 0, 1.55, .66, .44, far, False, 0, .32)
    for x, z, r in ((-2.5, 1.5, .28), (-1.9, 1.45, .32), (-1.25, 1.5, .25), (1.1, 1.5, .30), (1.75, 1.45, .33), (2.45, 1.5, .26)):
        heap(m, x, z, r, r * 1.5, 'THATCH', np.array((.90, .80, .64)), 5 if far else 8, .05, .72)
    return m


def pile(m, x, z, length, far, rows=3, turn=0.0, r=.105):
    """一垛原木，端面看得到年輪。"""
    c, s = math.cos(turn), math.sin(turn)
    d, across = v3(c, 0, -s), v3(s, 0, c)
    wide = rows + 2
    if far:                                                         # 一整塊，側面是樹皮、兩頭是年輪
        h = r * 2 * (1 + .87 * (rows - 1))
        for e in (-1, 1):
            a, b = across * (wide * r), across * ((wide - rows + 1) * r)
            at = v3(x, 0, z) + d * e * length / 2
            f = [at + a + v3(0, FOOT, 0), at - a + v3(0, FOOT, 0), at - b + v3(0, h, 0), at + b + v3(0, h, 0)]
            f = f if np.cross(f[1] - f[0], f[2] - f[0]) @ (d * e) > 0 else f[::-1]
            m.face(f, 'END', .95, uv=[(float(p @ across) * .76 + 9, .08 if p[1] < .1 else .92) for p in f])
            o = across * e
            f = [v3(x, 0, z) + o * wide * r + d * k * length / 2 + v3(0, FOOT, 0) for k in (-1, 1)] + [v3(x, 0, z) + o * (wide - rows + 1) * r + d * k * length / 2 + v3(0, h, 0) for k in (1, -1)]
            f = f if np.cross(f[1] - f[0], f[2] - f[0]) @ (o + v3(0, .3, 0)) > 0 else f[::-1]
            m.face(f, 'LOG', 1.05, v=[0 if p[1] < .1 else 1 for p in f])
        w = (wide - rows + 1) * r
        f = [v3(x, h, z) + d * a * length / 2 + across * b * w for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))]
        m.face(f if np.cross(f[1] - f[0], f[2] - f[0])[1] > 0 else f[::-1], 'LOG', 1.05, v=(0, 1, 1, 0) if np.cross(f[1] - f[0], f[2] - f[0])[1] > 0 else (0, 1, 1, 0))
        return
    rng = own(x, z)
    for j in range(rows):
        for i in range(wide - j):
            o = across * ((i - (wide - j - 1) / 2) * r * 2) + v3(x, r + j * r * 1.75, z)
            l, k = length / 2 * rng.uniform(.93, 1.03), r * rng.uniform(.86, 1.0)
            rod(m, o - d * l, o + d * l, k, 'LOG', 6, rng.uniform(.9, 1.18), caps=True)


def stump(m, x, z, r, h, far):
    n = 5 if far else 7
    rod(m, (x, SKIN, z), (x, h * .45, z), r * 1.45, 'LOG', n, .95, r1=r * 1.05)
    rod(m, (x, h * .45, z), (x, h, z), r * 1.05, 'LOG', n, 1.0, r1=r)
    k = own(x, z).randrange(32)
    m.face([v3(x + r * math.cos(-math.tau * i / n), h, z + r * math.sin(-math.tau * i / n)) for i in range(n)], 'END', 1.1, uv=[((k + .5) * .16 + .066 * math.cos(math.tau * i / n), .5 + .42 * math.sin(math.tau * i / n)) for i in range(n)])


def wood(level, far):
    """林場：砍過的樹樁、一垛垛原木、架著鋸的木馬、草屋。"""
    m, rng = Mesh(), random.Random(31)
    spots = []
    def stumps(n, x0, x1, z0, z1, gap):
        tries = 0
        while len(spots) < n and tries < 4000:
            tries += 1
            x, z = rng.uniform(x0, x1), rng.uniform(z0, z1)
            if all((x - a) ** 2 + (z - b) ** 2 > gap * gap for a, b in spots):
                spots.append((x, z))
        for x, z in spots:
            r = .07 + .06 * own(x, z).random()
            if not (far and own(z, x).random() < .3):
                stump(m, x, z, r, .12 + r * .8, far)
    if level == 0:
        sheet(m, blob(0, 0, 1.7, 1.25, 19, rng), .012, 'GRASS', np.array((.95, .92, .80)))
        stumps(8, -1.45, 1.45, -1.0, 1.0, .5)
        rod(m, (-.55, .07, -.45), (.55, .09, -.05), .075, 'LOG', 6, 1.1, caps=True, r1=.055)
        return m
    if level == 1:
        sheet(m, blob(0, -.15, 2.45, 2.15, 20, rng), .012, 'GRASS', np.array((1.08, .96, .80)))
        stumps(13, -2.1, 2.1, -1.9, -.3, .48)
        pile(m, .65, .55, 1.35, far)
        pile(m, .75, 1.45, 1.45, far)
        home(m, -1.25, .95, .74, .46, far, True, 0, .30)
        rod(m, (-.55, .06, .25), (-1.75, .06, .12), .07, 'LOG', 6, 1.15, caps=True, r1=.05)
        heap(m, -.35, 1.25, .2, .12, 'THATCH', np.array((.95, .78, .58)), 5 if far else 8)
        return m
    sheet(m, blob(0, 0, 3.15, 3.1, 22, rng), .012, 'GRASS', np.array((1.08, .96, .80)))
    stumps(20, -2.8, 2.8, -2.75, -.95, .5)
    for x, z, l in ((1.95, -.35, 1.5), (2.0, .65, 1.6), (.2, .15, 1.45), (.15, 1.15, 1.5), (2.0, 1.65, 1.5)):
        pile(m, x, z, l, far, 3 if z < 1.5 else 2)
    home(m, -2.15, 2.2, .86, .50, far, True, 0, .32)
    home(m, -1.05, 2.35, .70, .46, far, True, 0, .30)
    shed(m, -1.75, .75, 1.35, .80, .52, far, back=False)
    for z in (.62, .88):
        rod(m, (-2.3, .30, z), (-1.2, .30, z), .07, 'LOG', 4 if far else 6, 1.15, caps=not far)
    for x in (-2.15, -1.35):
        rod(m, (x, FOOT, .5), (x, .28, 1.0), .03, 'LOG', 3, 1.0)
        rod(m, (x, FOOT, 1.0), (x, .28, .5), .03, 'LOG', 3, 1.0)
    for x, z, X, Z in ((-2.7, -.35, -1.35, -.2), (-.95, -.55, -.75, .55)):
        rod(m, (x, .07, z), (X, .07, Z), .08, 'LOG', 4 if far else 6, 1.1, caps=not far, r1=.055)
    for x, z, r in ((-.55, 1.75, .26), (.55, 2.35, .22)):
        heap(m, x, z, r, r * .6, 'THATCH', np.array((.95, .78, .58)), 5 if far else 8)
    return m


SITES = {'grain': grain, 'iron': iron, 'salt': salt, 'well': well, 'horse': horse, 'wood': wood}


def site(make, level, far):
    global FAR
    FAR = far
    return make(level, far)


def models():
    return {f'realm-{k}{n}': ((lambda far, f=f, n=n: site(f, n, far)), None) for k, f in SITES.items() for n in range(3)}
