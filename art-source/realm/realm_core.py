"""大地圖模型的共用工具：有貼圖座標的網格、屋頂、遮蔽和日照、存檔。

座標：x 東、y 上、z 北，一單位一公里。三角形照右手定則逆時針是正面，和戰場的模型一樣。
貼圖只有一張圖集（atlas.py），每個面指定用哪一列（材料）。u 沿著面的水平方向 T = 上 × 法線，
v 沿著面往上 B = 法線 × T；平放的面 T = +x、B = -z。遊戲用同一條規則把法線貼圖轉回來，所以不用存切線。
"""
import math
import random
import struct

import numpy as np
import bpy  # noqa: F401  先載入，才找得到 mathutils
from mathutils.bvhtree import BVHTree

from atlas import rows

ROW = rows()
UP = np.array((0., 1, 0))
SUN = np.array((-.62, .52, .42)) / np.linalg.norm((-.62, .52, .42))      # RealmLand.Sun，z 改成朝北
DEEP = -2.0                                                             # 牆和臺基往地下伸多少
FOOT = -.3                                                              # 屋子往地下伸多少
UNIT = 1 / 2000                                                         # 存檔時座標的單位


def unit(v):
    v = np.asarray(v, float)
    return v / max(np.linalg.norm(v), 1e-12)


def v3(x, y, z):
    return np.array((x, y, z), float)


def tangent(n):
    return unit(np.cross(UP, n)) if abs(n[1]) < .98 else v3(1, 0, 0)


class Mesh:
    def __init__(self):
        self.faces = []                 # (點, 法線, 貼圖座標, 深淺, 第幾塊, 是不是國色, 種類)
        self.piece, self.at = -1, []    # 可以單獨拿掉的一塊，和它的位置
        self.shift = 0.
        self.turn, self.to = 0., (0., 0.)       # 接下來的面先轉、再移

    def part(self, x, z):
        """接下來的面屬於新的一塊。"""
        self.at.append((x, z))
        self.piece = len(self.at) - 1

    def face(self, pts, row, tint=1.0, v=None, normals=None, u=None, dyed=False, base=0.0, uv=None, kind=0):
        """一個平的凸多邊形。v 是每一點在那一列裡多高（0 到 1），不給就照實際高度從 base 量起；u 是水平的起點（公尺量在 T 上），不給就照位置。uv 直接給（水平幾公里, 列裡多高 0 到 1）。
        kind：0 一般、1 葉子、2 自己發亮、3 田（貼圖照季節換列）、4 貼地的面。2 以上都不投影子。"""
        p = np.array([spin(q, self.turn) for q in pts]) + v3(self.to[0], 0, self.to[1])
        n = np.zeros(3)
        for i in range(1, len(p) - 1):
            n += np.cross(p[i] - p[0], p[i + 1] - p[0])
        if np.linalg.norm(n) < 1e-9:
            return
        n = unit(n)
        T, (lo, hi, tall, wide) = tangent(n), ROW[row]
        B = np.cross(n, T)
        s = p @ T
        s = s - s.min() + u if u is not None else s + self.shift
        t = np.asarray(v, float) if v is not None else ((p[:, 1] - base) / B[1] if abs(n[1]) < .98 else p @ B - (p @ B).min()) / tall
        if uv is not None:
            s, t = np.array(uv, float).T
        t = lo + (hi - lo) * np.clip(t, .03, .97)
        s = s / wide
        s -= math.floor(s.min())
        self.faces.append((p, np.repeat(n[None], len(p), 0) if normals is None else np.array([unit(spin(q, self.turn)) for q in normals]), np.c_[s, t], np.broadcast_to(np.asarray(tint, float), (len(p), 3)).copy(), self.piece, dyed, kind))

    def box(self, lo, hi, row, tint=1.0, top=None, skip='y', turn=0.0, at=(0, 0), v=None):
        """長方體，繞 at 轉 turn。top 是頂面用的材料；skip 列出不做的面（x X y Y z Z）。"""
        x0, y0, z0 = lo
        x1, y1, z1 = hi
        k = [v3(x, y, z) for y in (y0, y1) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
        k = [spin(q, turn, at) for q in k]
        for name, ix in (('z', (1, 0, 4, 5)), ('X', (2, 1, 5, 6)), ('Z', (3, 2, 6, 7)), ('x', (0, 3, 7, 4))):
            if name not in skip:
                self.face([k[i] for i in ix], row, tint, v=v and (v[0], v[0], v[1], v[1]), base=y0)
        if 'Y' not in skip:
            self.face([k[i] for i in (7, 6, 5, 4)], top or row, tint, v=None if top else (.3, .3, .7, .7))
        if 'y' not in skip:
            self.face([k[i] for i in (0, 1, 2, 3)], row, tint, v=(.3, .3, .7, .7))

    @property
    def count(self):
        return sum(len(f[0]) - 2 for f in self.faces)


def spin(p, turn, at=(0, 0)):
    """繞直軸轉。turn 是弧度，90 度時 +x 轉到 -z。"""
    if not turn:
        return np.asarray(p, float)
    c, s, x, z = math.cos(turn), math.sin(turn), p[0] - at[0], p[2] - at[1]
    return v3(at[0] + x * c + z * s, p[1], at[1] - x * s + z * c)


# ---------------------------------------------------------------- 屋頂和房子

def ridge(m, a, b, r, tint=1.0, ends=True):
    """一條屋脊：三角形的稜。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    side = unit(np.cross(b - a, UP)) * r
    lift, sink = v3(0, r * 1.25, 0), v3(0, -r * .5, 0)
    m.face([a + side + sink, a + lift, b + lift, b + side + sink] if np.dot(np.cross(lift - side - sink, b - a), side) > 0 else [b + side + sink, b + lift, a + lift, a + side + sink], 'RIDGE', tint, v=(.5, .95, .95, .5))
    m.face([b - side + sink, b + lift, a + lift, a - side + sink] if np.dot(np.cross(lift + side - sink, a - b), -side) > 0 else [a - side + sink, a + lift, b + lift, b - side + sink], 'RIDGE', tint, v=(.5, .95, .95, .5))
    if ends:
        for q, o in ((a, a - b), (b, b - a)):
            t = [q + side + sink, q - side + sink, q + lift]
            m.face(t if np.dot(np.cross(t[1] - t[0], t[2] - t[0]), o) > 0 else t[::-1], 'RIDGE', tint * .9, v=(.3, .3, .8))


def roof(m, x0, x1, z0, z1, y, high, hip=0.0, kind='TILE', tint=1.0, axis='x', thick=.035, ridges=1, turn=0.0, at=(0, 0)):
    """兩坡（hip = 0）或四坡（hip 是正脊兩頭各縮多少）的屋頂。x0…z1 是簷口，y 是簷口的高，axis 是正脊的方向。
    ridges：0 不做脊、1 只做正脊、2 連四條斜脊。body 是山牆的材料（兩坡才有）。"""
    S = lambda p: spin(p, turn, at)
    if axis == 'x':
        A, B, C, D = (x0, z0), (x1, z0), (x1, z1), (x0, z1)
        mid = (z0 + z1) / 2
        R0, R1 = v3(x0 + hip, y + high, mid), v3(x1 - hip, y + high, mid)
    else:
        A, B, C, D = (x0, z1), (x0, z0), (x1, z0), (x1, z1)
        mid = (x0 + x1) / 2
        R0, R1 = v3(mid, y + high, z1 - hip), v3(mid, y + high, z0 + hip)
    a, b, c, d = (v3(p[0], y, p[1]) for p in (A, B, C, D))
    tall, edge = ROW[kind][2], 'EAVE' if kind == 'TILE' else 'THATCH'
    down = v3(0, -thick, 0)
    ev = (.1, .1, .9, .9) if kind == 'TILE' else (.0, .0, .12, .12)
    slope = math.hypot(high, (mid - (z0 if axis == 'x' else x0)))
    k = min(1., slope / tall)
    for p, q, t, s in ((a, b, R1, R0), (c, d, R0, R1)):        # 兩面長的坡。面的順序：從外面看逆時針
        m.face([S(q), S(p), S(s), S(t)], kind, tint, v=(0, 0, k, k))
        m.face([S(q + down), S(p + down), S(p), S(q)], edge, tint, v=ev)
    for p, q, t in ((b, c, R1), (d, a, R0)):
        if hip > 1e-6:
            m.face([S(q), S(p), S(t)], kind, tint * .99, v=(0, 0, min(1., math.hypot(high, hip) / tall)))
            m.face([S(q + down), S(p + down), S(p), S(q)], edge, tint, v=ev)
        elif thick and ridges:                                 # 懸山：山面露出來的厚度
            for e, f in ((p, t), (t, q)):
                m.face([S(f + down), S(e + down), S(e), S(f)], 'WOOD', tint * .9, v=(.3, .3, .6, .6))
    if ridges:
        lift = v3(0, .004, 0)
        ridge(m, S(R0 + lift), S(R1 + lift), .026 if kind == 'TILE' else .03, tint if kind == 'TILE' else tint * np.array((1.25, 1.0, .68)) * .95)
        if ridges > 1 and hip > 1e-6:
            for p, t in ((a, R0), (d, R0), (b, R1), (c, R1)):
                ridge(m, S(p), S(t), .018, tint, ends=False)


def hall(m, cx, cz, w, l, y, tall, high, wall='HALL', kind='TILE', over=.1, hip=None, axis='x', tint=1.0, rtint=1.0, ridges=1, turn=0.0, foot=None, thick=.035, u=None):
    """一間房子：四面牆加屋頂，w 是東西、l 是南北。hip 是 None 時兩坡、山牆到頂。foot 是牆腳往下伸到哪裡。"""
    at, x0, x1, z0, z1 = (cx, cz), cx - w / 2, cx + w / 2, cz - l / 2, cz + l / 2
    S = lambda *p: spin(p, turn, at)
    top, foot = y + tall, y if foot is None else foot
    pitch = high / ((l if axis == 'x' else w) / 2 + over)
    for (ax, az), (bx, bz), gable in (((x1, z0), (x0, z0), axis != 'x'), ((x1, z1), (x1, z0), axis == 'x'), ((x0, z1), (x1, z1), axis != 'x'), ((x0, z0), (x0, z1), axis == 'x')):
        pts, vs = [S(ax, foot, az), S(bx, foot, bz), S(bx, top, bz), S(ax, top, az)], [0, 0, 1, 1]
        row = wall
        if gable and hip is None:
            row = 'PLASTER' if wall != 'HALL' else 'HALL'
            pts.insert(3, S((ax + bx) / 2, top + high - over * pitch - .01, (az + bz) / 2))
            vs.insert(3, 1)
        m.face(pts, row, tint, v=vs, u=u)
    roof(m, x0 - over, x1 + over, z0 - over, z1 + over, top, high, hip or 0.0, kind, rtint, axis, thick, ridges, turn, at)


# ---------------------------------------------------------------- 遮蔽和日照

def _rays(n):
    r, out = random.Random(1), []
    for i in range(n):
        s, a = (i + r.random()) / n, math.tau * (i * .618034 + r.random() * .15)
        out.append((math.sqrt(s) * math.cos(a), math.sqrt(s) * math.sin(a), math.sqrt(1 - s)))
    return np.array(out)


def bake(m, around=None, rays=40, near=.45, far=3.2, sun=True):
    """每個角算兩個數：看得到多少天（乘進顏色）、曬不曬得到太陽（另外存）。太陽的方向是固定的，城也不會轉，所以可以先算。"""
    tris = []
    for f in m.faces + (around.faces if around else []):
        p = f[0]
        tris += [(p[0], p[i], p[i + 1]) for i in range(1, len(p) - 1)]
    g = 40.
    tris += [((-g, 0, -g), (-g, 0, g), (g, 0, g)), ((-g, 0, -g), (g, 0, g), (g, 0, -g))]
    v = np.array(tris, float).reshape(-1, 3)
    tree = BVHTree.FromPolygons(v.tolist(), np.arange(len(v)).reshape(-1, 3).tolist())
    dirs, done, out = _rays(rays), {}, []
    rng = random.Random(5)
    beams = [unit(SUN + np.array([rng.uniform(-.05, .05) for _ in range(3)])).tolist() for _ in range(6)]
    for p, n, uv, c, k, d, kind in m.faces:
        mid, ao, lit = p.mean(0), [], []
        for q, o in zip(p, n):
            key = tuple(np.round(q, 3)) + tuple(np.round(o, 2)) + tuple(np.round(unit(mid - q), 1))
            if key not in done:
                x = tangent(o)
                turn, a, b, s = dirs @ np.array((x, np.cross(o, x), o)), 0., 0., 0
                for i, t in enumerate((.08, .25, .5)):
                    e = q + (mid - q) * t + o * .006
                    e[1] = max(e[1], .05)                       # 埋在地下的牆腳照地面算
                    eye = e.tolist()
                    for w in turn[i::3]:
                        hit = tree.ray_cast(eye, w.tolist(), far)
                        if hit[0] is not None:
                            a += max(0., 1 - hit[3] / near)
                            b += (1 - hit[3] / far) * (w[1] > -.1)
                    if sun and o @ SUN > 0:
                        s += sum(tree.ray_cast(eye, w, 9.)[0] is None for w in beams[i * 2:i * 2 + 2])
                done[key] = (((1 - .60 * min(1., a / rays * 1.2)) * (1 - .36 * b / rays)) ** .5, (.25 + .75 * s / 6) if sun else 1.)      # 陰影裡留兩成五，當作地面反射的光。開根號：著色器把顏色轉成線性時會再變暗
            a, s = done[key]
            ao.append(a)
            lit.append(s)
        out.append((p, n, uv, np.c_[c * np.array(ao)[:, None], lit], k, d, kind))
    m.faces = out
    return m


# ---------------------------------------------------------------- 存檔

VERTEX = np.dtype([('p', '<i2', 3), ('n', 'i1', 3), ('c', 'u1', 4), ('kind', 'u1'), ('uv', '<u2', 2)])
assert VERTEX.itemsize == 18


def pack(m):
    """一級精細度。先圖集的三角形、再國色的；可以單獨拿掉的塊照順序排在一起。"""
    order = sorted(range(len(m.faces)), key=lambda i: (m.faces[i][5], m.faces[i][4]))
    seen, verts, index, counts, spans = {}, [], [], [0, 0], {}
    for i in order:
        p, n, uv, c, k, dyed, kind = m.faces[i]
        ix = []
        for a, b, t, q in zip(p, n, uv, c):
            key = (*np.round(a / UNIT).astype(int), *np.round(b * 127).astype(int), *np.round(np.clip(q, 0, 1) * 255).astype(int), kind, int(round(t[0] * 8192)), int(round(t[1] * 65535)))
            assert max(map(abs, key[:3])) < 32768 and key[11] < 65536, key
            if key not in seen:
                seen[key] = len(verts)
                verts.append(key)
            ix.append(seen[key])
        first = sum(counts)
        flip = len(p) == 4 and np.linalg.norm(p[0] - p[2]) > np.linalg.norm(p[1] - p[3]) + 1e-9
        ix = ix[1:] + ix[:1] if flip else ix
        for j in range(1, len(ix) - 1):
            a, b, e = (np.array(verts[ix[h]][:3], float) for h in (0, j, j + 1))
            if np.linalg.norm(np.cross(b - a, e - a)) < 1:
                continue
            index += [ix[0], ix[j], ix[j + 1]]
            counts[int(dyed)] += 3
        if k >= 0 and not dyed:
            s = spans.setdefault(k, [first, 0])
            s[1] = sum(counts) - s[0]
    assert len(verts) < 65536, len(verts)
    data = np.zeros(len(verts), VERTEX)
    a = np.array(verts, int)
    data['p'], data['n'], data['c'], data['uv'] = a[:, :3], a[:, 3:6], a[:, 6:10], a[:, 11:13]
    data['kind'] = a[:, 10]
    out = struct.pack('<4i', len(verts), counts[0], counts[1], len(spans))
    for k, (first, n) in sorted(spans.items()):
        out += struct.pack('<2f2i', *m.at[k], first, n)
    return out + data.tobytes() + np.array(index, '<u2').tobytes(), sum(counts) // 3


def save(path, lods):
    packed = [pack(m) for m in lods]
    with open(path, 'wb') as f:
        f.write(b'WUZ6' + struct.pack('<fi', UNIT, len(lods)) + b''.join(p for p, _ in packed))
    return [n for _, n in packed]
