"""戰場樹石共用的工具：三角形的容器、枝幹、平面切出來的石塊、烘進頂點色的遮蔽、存檔。

座標和遊戲一樣：單位公尺，y 向上，三角形逆時針為正面。顏色直接就是遊戲裡乘光線的 sRGB，沒有貼圖。
"""
import itertools
import math
import random
import struct

import bpy  # 要先載入，mathutils 才找得到  # noqa: F401
import numpy as np
from mathutils.bvhtree import BVHTree


def rgb(h):
    return np.array([(h >> 16 & 255) / 255, (h >> 8 & 255) / 255, (h & 255) / 255])


def v3(*p):
    return np.array(p, float)


def unit(a):
    a = np.asarray(a, float)
    return a / max(np.linalg.norm(a), 1e-12)


def mix(a, b, k):
    return a + (b - a) * k


def smooth(a, b, x):
    t = min(1., max(0., (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def frame(d):
    """和 d 垂直的兩個方向，u × w = d。"""
    d = unit(d)
    u = unit(np.cross((0, 1, 0) if abs(d[1]) < .9 else (0, 0, 1), d))
    return u, np.cross(d, u)


class Mesh:
    """三角形：座標、法線、顏色，還有額外的風（柳條這種自己會甩的）。"""

    def __init__(self, seed=0):
        self.P, self.N, self.C, self.S = [], [], [], []
        self.rnd = random.Random(seed)

    def any(self, a, b):
        return self.rnd.uniform(a, b)

    @property
    def count(self):
        return len(self.P)

    def tri(self, a, b, c, ca, cb=None, cc=None, out=None, round_=None, sway=(0, 0, 0)):
        """out 是大概朝外的方向，繞反了會倒過來。round_ = (中心, 幾成) 把法線往「從中心朝外」混，一團葉子受光才會連成一氣。"""
        p = np.array([a, b, c], float)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        if np.linalg.norm(n) < 1e-7:
            return
        col = np.array([ca, ca if cb is None else cb, ca if cc is None else cc], float)
        s = np.array(sway, float)
        if out is not None and n @ np.asarray(out, float) < 0:
            p, col, s, n = p[::-1], col[::-1], s[::-1], -n
        n = unit(n)
        ns = np.tile(n, (3, 1))
        if round_ is not None:
            mid, k = round_
            ns = np.array([unit(n * (1 - k) + unit(q - mid) * k) for q in p])
        self.P.append(p); self.N.append(ns); self.C.append(col); self.S.append(s)

    def poly(self, pts, c, out, cols=None):
        for i in range(1, len(pts) - 1):
            if cols is None:
                self.tri(pts[0], pts[i], pts[i + 1], c, out=out)
            else:
                self.tri(pts[0], pts[i], pts[i + 1], cols[0], cols[i], cols[i + 1], out=out)

    def limb(self, at, r, sides, root, tip, flare=0):
        """沿著一串點拉出一根枝幹，每一面深淺略有不同；flare 是根部往外張的幾條稜。末端收成尖。"""
        at = [np.asarray(p, float) for p in at]
        u, rings = None, []
        turn = self.any(0, 6)
        for i, p in enumerate(at):
            d = unit(at[min(i + 1, len(at) - 1)] - at[max(i - 1, 0)])
            u = frame(d)[0] if u is None else unit(u - d * (u @ d))      # 方向一路帶著走，枝幹才不會扭
            w = np.cross(d, u)
            k = [r[i] * (1 + (flare * (.5 if j % 2 else -.1) if i < 2 and flare else 0)) for j in range(sides)]
            rings.append([p + (u * math.cos(turn + j * math.tau / sides) + w * math.sin(turn + j * math.tau / sides)) * k[j] for j in range(sides)])
        n = len(at) - 1
        for i in range(n):
            mid = (at[i] + at[i + 1]) / 2
            for j in range(sides):
                a, b, c, d = rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][j], rings[i + 1][(j + 1) % sides]
                shade = .86 + (j * 7 + i * 3) % 5 * .06
                ca, cb = mix(root, tip, i / n) * shade, mix(root, tip, (i + 1) / n) * shade
                o = (a + b + c + d) / 4 - mid
                if i == n - 1 and r[-1] < .03:      # 尖端
                    self.tri(a, b, at[-1], ca, ca, cb, o)
                else:
                    self.tri(a, b, c, ca, ca, cb, o)
                    self.tri(b, d, c, ca, cb, cb, o)

    def wind(self, f):
        """每個點晃多少由位置決定，枝和葉才不會分開；柳條再加自己的。根部一律不動。"""
        for p, s in zip(self.P, self.S):
            for k in range(3):
                s[k] = 0 if p[k][1] <= .06 else min(1., f(p[k]) + s[k])


def path(a, b, bend, n):
    a, b, bend = (np.asarray(q, float) for q in (a, b, bend))
    return [a + (b - a) * t + bend * (4 * t * (1 - t)) for t in (i / n for i in range(n + 1))]


def taper(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]


# ---------------------------------------------------------------- 實心的石塊：一堆平面圍出來的凸多面體

def solid(planes):
    """planes 是 (朝外的法線, 離原點多遠)。回傳每個面的角，已照順序排好；被切光的面是空的。"""
    N, D = np.array([p[0] for p in planes]), np.array([p[1] for p in planes])
    ix = np.array(list(itertools.combinations(range(len(N)), 3)))
    A = N[ix]
    det = np.linalg.det(A)
    ok = np.abs(det) > 1e-7
    ix, A = ix[ok], A[ok]
    x = np.linalg.solve(A, D[ix][:, :, None])[:, :, 0]
    inside = (x @ N.T <= D + 1e-7).all(1)
    ix, x = ix[inside], x[inside]
    out = []
    for k, n in enumerate(N):
        q = x[(ix == k).any(1)]
        pts = []
        for p in q:
            if all(np.linalg.norm(p - o) > 1e-5 for o in pts):
                pts.append(p)
        if len(pts) < 3:
            out.append([])
            continue
        mid = sum(pts) / len(pts)
        u, w = frame(n)
        pts.sort(key=lambda p: math.atan2((p - mid) @ w, (p - mid) @ u))
        out.append(pts)
    return out


def chamfer(planes, wide, sharp=.82, where=lambda mid, n: True):
    """每條夠銳的稜削掉一小條。wide 是數字，或 (稜的中點, 新面的法線) → 寬。回傳新的平面，原來的排在前面。"""
    faces, more = solid(planes), []
    for i, j in itertools.combinations(range(len(planes)), 2):
        a, b = faces[i], faces[j]
        both = [p for p in a if any(np.linalg.norm(p - q) < 1e-4 for q in b)]
        ni, nj = planes[i][0], planes[j][0]
        if len(both) < 2 or ni @ nj > sharp:
            continue
        mid, n = (both[0] + both[1]) / 2, unit(ni + nj)
        if np.linalg.norm(both[0] - both[1]) < .06 or not where(mid, n):
            continue
        more.append((n, mid @ n - (wide(mid, n) if callable(wide) else wide)))
    return planes + more


# ---------------------------------------------------------------- 遮蔽

def _rays(n, seed=1):
    r, out = random.Random(seed), []
    for i in range(n):
        u, a = (i + r.random()) / n, math.tau * (i * .618034 + r.random() * .15)
        s = math.sqrt(u)
        out.append((s * math.cos(a), s * math.sin(a), math.sqrt(1 - u)))
    return np.array(out)


def shade(m, ground, near=.5, far=3., dim=.5, deep=.4, rays=36):
    """縫隙、葉團裡面、貼地的地方變暗，乘進顏色。用面的法線量，不用混過的。"""
    P = np.array(m.P)
    g = 30.
    v = np.concatenate([P.reshape(-1, 3), np.array([(-g, ground, -g), (-g, ground, g), (g, ground, g), (-g, ground, -g), (g, ground, g), (g, ground, -g)])])
    tree = BVHTree.FromPolygons(v.tolist(), np.arange(len(v)).reshape(-1, 3).tolist())
    dirs, done = _rays(rays), {}
    for t, p in enumerate(P):
        n = unit(np.cross(p[1] - p[0], p[2] - p[0]))
        mid = p.mean(0)
        u, w = frame(n)
        for k in range(3):
            key = tuple(np.round(p[k], 3)) + tuple(np.round(n, 1))
            if key not in done:
                a = b = 0.
                turned = dirs @ np.array((u, w, n))
                for i, part in enumerate((.1, .35)):
                    eye = p[k] + (mid - p[k]) * part + n * .01
                    eye[1] = max(eye[1], ground + .02)
                    for d in turned[i::2]:
                        hit = tree.ray_cast(eye.tolist(), d.tolist(), far)
                        if hit[0] is not None:
                            a += max(0., 1 - hit[3] / near)
                            b += 1 - hit[3] / far
                done[key] = (1 - dim * min(1., a / rays * 1.3)) * (1 - deep * b / rays)
            m.C[t][k] = m.C[t][k] * done[key]
    return m


def seen(m):
    """從戰場鏡頭會有的角度看過去，看得到的那些地方平均是什麼顏色，和總共看到多少。"""
    P, C = np.array(m.P), np.array(m.C).mean(1)
    tree = BVHTree.FromPolygons(P.reshape(-1, 3).tolist(), np.arange(len(P) * 3).reshape(-1, 3).tolist())
    size, mid, got = np.abs(P).max() + .5, v3(0, P[:, :, 1].max() / 2, 0), []
    for a in range(8):
        for up in (.25, .6, 1.):
            d = v3(-math.cos(a * .785) * math.cos(up), -math.sin(up), -math.sin(a * .785) * math.cos(up))
            u, w = frame(d)
            for i in range(-12, 13):
                for j in range(-12, 13):
                    hit = tree.ray_cast((mid + (u * i + w * j) * size / 12 - d * 50).tolist(), d.tolist())
                    if hit[2] is not None and hit[0][1] > .02:
                        got.append(C[hit[2]])
    return np.mean(got, 0), len(got)


def match(near, far):
    """遠看那一級的顏色調到和近看的一樣，換級的時候樹林才不會忽明忽暗。"""
    k = seen(near)[0] / seen(far)[0]
    for c in far.C:
        c *= k
    return far


# ---------------------------------------------------------------- 存檔

VERTEX = np.dtype([('p', '<i2', 3), ('n', 'i1', 3), ('c', 'u1', 3), ('s', 'u1')])
assert VERTEX.itemsize == 13


def save(name, lods):
    """寫成 WUZ7，格式見 docs/models.md。回傳每一級的三角形數。"""
    scale = max(np.abs(np.array(m.P)).max() for m in lods) / 32000
    data, tris = b'WUZ7' + struct.pack('<f', scale), []
    for m in lods:
        q = np.round(np.array(m.P) / scale).astype(np.int64)
        keep = np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]).astype(float), axis=1) * scale * scale > 1e-7
        out = np.zeros((keep.sum(), 3), VERTEX)
        out['p'], out['n'] = q[keep], np.round(np.array(m.N)[keep] * 127)
        out['c'] = np.round(np.clip(np.array(m.C)[keep], 0, 1) * 255)
        out['s'] = np.round(np.clip(np.array(m.S)[keep], 0, 1) * 255)
        data += struct.pack('<i', len(out)) + out.tobytes()
        tris.append(len(out))
    with open(name, 'wb') as f:
        f.write(data)
    return tris
