"""攻城零件共用的建模工具：面、樑柱、夯土牆、垛口、瓦頂，和烘進頂點色的環境遮蔽。

座標和遊戲一樣：單位公尺，x 朝城外、y 向上、z 沿著城牆，三角形逆時針為正面。
每個面記自己的角、顏色；顏色直接就是遊戲裡乘光線的 sRGB，沒有貼圖。
"""
import math
import random

import bpy  # 要先載入，mathutils 才找得到  # noqa: F401
import numpy as np
from mathutils.bvhtree import BVHTree


def rgb(h):
    return np.array([(h >> 16 & 255) / 255, (h >> 8 & 255) / 255, (h & 255) / 255])


EARTH, PLASTER, PATH = rgb(0xbd9f74), rgb(0xc8ae84), rgb(0xbfa67e)
WOOD, BEAM, POST, PLANK, DARK, PALE = rgb(0x674a35), rgb(0x66462f), rgb(0x8a4a33), rgb(0x7f5f43), rgb(0x2b1f18), rgb(0xc8b28c)
TILE, RIDGE, BRONZE, GOLD, IRON = rgb(0x73727a), rgb(0x605f67), rgb(0x8f7038), rgb(0xbd9748), rgb(0x45454b)
ROPE, HIDE, THATCH, STONE = rgb(0xa08a62), rgb(0xa98b62), rgb(0xa08a55), rgb(0x8f8878)


def v3(*p):
    return np.array(p, float)


def unit(a):
    a = np.asarray(a, float)
    return a / max(np.linalg.norm(a), 1e-12)


class Face:
    """一個面：角的座標、顏色、法線（都是 n×3，平面著色時法線每個角一樣）、遮蔽的強度。
    link 是 (四個角, 每個角對它們的比重)：遮蔽改用那四個角內插，大塊的面中間挖洞時才不會有暗斑。"""
    __slots__ = 'p', 'c', 'n', 'ao', 'link'

    def __init__(self, p, c, n, ao=1.0, link=None):
        self.p, self.c, self.n, self.ao, self.link = p, c, n, ao, link


class Mesh:
    """一堆面，和往裡面加形體的方法。"""

    def __init__(self, seed=0):
        self.faces = []
        self.rnd = random.Random(seed)

    # ---- 面 ----

    def face(self, pts, c, out=None, normals=None, ao=1.0, link=None):
        """一個面。out 是大概朝外的方向，繞反了會自動倒過來；c 是一個顏色，或每個角一個。"""
        p = np.array([np.asarray(q, float) for q in pts])
        c = np.asarray(c, float)
        c = np.tile(c, (len(p), 1)) if c.ndim == 1 else c.copy()
        n = np.zeros(3)
        for a, b in zip(p, np.roll(p, -1, 0)):      # Newell：不完全平的四邊形也有一個平均的法線
            n += np.cross(a, b)
        if np.linalg.norm(n) < 1e-9:
            return
        n = unit(n)
        if out is not None and n @ np.asarray(out, float) < 0:
            p, c, n = p[::-1], c[::-1], -n
            normals = None if normals is None else np.asarray(normals)[::-1]
            link = None if link is None else (link[0], link[1][::-1])
        self.faces.append(Face(p, c, np.tile(n, (len(p), 1)) if normals is None else np.asarray(normals, float), ao, link))

    def strip(self, a, b, c, out, ca=None, cb=None, ao=1.0):
        """兩條折線之間的帶子，兩邊的點數可以不同。ca、cb 是兩邊的顏色。"""
        ca, cb = c if ca is None else ca, c if cb is None else cb
        la = np.r_[0, np.cumsum([np.linalg.norm(np.subtract(q, p)) for p, q in zip(a, a[1:])])]
        lb = np.r_[0, np.cumsum([np.linalg.norm(np.subtract(q, p)) for p, q in zip(b, b[1:])])]
        la, lb, i, j = la / max(la[-1], 1e-9), lb / max(lb[-1], 1e-9), 0, 0
        while i < len(a) - 1 or j < len(b) - 1:
            if i < len(a) - 1 and j < len(b) - 1 and abs(la[i + 1] - lb[j + 1]) < 1e-6:
                self.face([a[i], a[i + 1], b[j + 1], b[j]], [ca, ca, cb, cb], out, ao=ao)
                i, j = i + 1, j + 1
            elif j == len(b) - 1 or i < len(a) - 1 and la[i + 1] < lb[j + 1]:
                self.face([a[i], a[i + 1], b[j]], [ca, ca, cb], out, ao=ao)
                i += 1
            else:
                self.face([a[i], b[j + 1], b[j]], [ca, cb, cb], out, ao=ao)
                j += 1

    # ---- 形體 ----

    def box(self, lo, hi, c, skip='', taper=(0, 0), ao=1.0, axes=None, at=(0, 0, 0), ends=None):
        """方塊。skip 是不做的面（x、X、y、Y、z、Z：小寫是負的那一面）；taper 是頂面在 x、z 各往內收多少；
        axes、at 把方塊擺到別的方向；ends 是 z 兩端另外的顏色（看得到年輪的木頭斷面）。"""
        (x0, y0, z0), (x1, y1, z1), (tx, tz) = lo, hi, taper
        m = np.eye(3) if axes is None else np.array(axes, float)
        P = lambda x, y, z: np.asarray(at, float) + np.array((x, y, z)) @ m
        a, b, d, e = P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1)
        A, B, D, E = P(x0 + tx, y1, z0 + tz), P(x1 - tx, y1, z0 + tz), P(x1 - tx, y1, z1 - tz), P(x0 + tx, y1, z1 - tz)
        end = c if ends is None else ends
        for k, q, o, col in (('x', (a, A, E, e), (-1, 0, 0), c), ('X', (b, d, D, B), (1, 0, 0), c), ('y', (a, b, d, e), (0, -1, 0), c),
                             ('Y', (A, B, D, E), (0, 1, 0), c), ('z', (a, b, B, A), (0, 0, -1), end), ('Z', (e, d, D, E), (0, 0, 1), end)):
            if k not in skip:
                self.face(q, col, np.array(o, float) @ m, ao=ao)

    def beam(self, a, b, w, h, c, up=(0, 1, 0), skip='', ends=None, ao=1.0):
        """從 a 到 b 的方木，w 寬、h 高，中心線就是 ab。"""
        a, b = np.asarray(a, float), np.asarray(b, float)
        z = unit(b - a)
        x = unit(np.cross(up, z))
        y = np.cross(z, x)
        self.box((-w / 2, -h / 2, 0), (w / 2, h / 2, np.linalg.norm(b - a)), c, skip, axes=(x, y, z), at=a, ends=ends, ao=ao)

    def rod(self, a, b, r, c, n=6, r2=None, caps='ab', ends=None, turn=0.0, round_=False, ao=1.0):
        """從 a 到 b 的圓木，n 邊。caps：哪幾頭要封。round_ 用平滑的法線。"""
        a, b = np.asarray(a, float), np.asarray(b, float)
        r2 = r if r2 is None else r2
        z = unit(b - a)
        x = unit(np.cross((0, 1, 0) if abs(z[1]) < .9 else (1, 0, 0), z))
        y = np.cross(z, x)
        d = [math.cos(t) * x + math.sin(t) * y for t in (turn + math.tau * k / n for k in range(n))]
        for i in range(n):
            p, q = d[i], d[(i + 1) % n]
            self.face([a + p * r, a + q * r, b + q * r2, b + p * r2], c, p + q, [p, q, q, p] if round_ else None, ao=ao)
        end = c if ends is None else ends
        if 'a' in caps:
            self.face([a + p * r for p in d], end, -z, ao=ao)
        if 'b' in caps:
            self.face([b + p * r2 for p in d], end, z, ao=ao)

    def sweep(self, pts, side, sect, c, closed=False, caps='ab', sizes=None, ao=1.0):
        """沿著一條平面折線掃出來的長條（繩子、鉤子、門環），轉彎處斜接，不留縫。
        side 是折線那個平面的法線；sect 是斷面的角：(平面裡垂直走向的距離, 沿 side 的距離)；sizes 是每一點的粗細。"""
        pts, side, n = [np.asarray(p, float) for p in pts], unit(side), len(pts)
        d = [unit(pts[(i + 1) % n] - pts[i]) for i in range(n if closed else n - 1)]
        rings = []
        for i, p in enumerate(pts):
            a, b = (np.cross(side, q) for q in ((d[i - 1], d[i]) if closed else (d[max(i - 1, 0)], d[min(i, n - 2)])))
            m, k = unit(a + b), 1 if sizes is None else sizes[i]
            rings.append([p + m * u * k / max(m @ a, .4) + side * v * k for u, v in sect])
        for a, b in zip(rings, rings[1:] + (rings[:1] if closed else [])):
            mid = sum(a + b) / (2 * len(a))
            for i in range(len(a)):
                j = (i + 1) % len(a)
                self.face([a[i], a[j], b[j], b[i]], c, (a[i] + b[j]) / 2 - mid, ao=ao)
        if not closed:
            for on, ring, o in (('a' in caps, rings[0], -d[0]), ('b' in caps, rings[-1], d[-1])):
                if on:
                    self.face(ring, c, o, ao=ao)

    def add(self, other, axes=None, at=(0, 0, 0), mirror=False, tint=1.0):
        """把另一堆面擺進來；mirror 是 z 左右翻面。"""
        m = np.eye(3) if axes is None else np.array(axes, float)
        s = np.array((1, 1, -1.0)) if mirror else np.ones(3)
        for f in other.faces:
            p, n, c = (f.p * s) @ m + np.asarray(at, float), (f.n * s) @ m, f.c * tint
            self.faces.append(Face(p[::-1], c[::-1], n[::-1], f.ao) if mirror else Face(p, c, n, f.ao))

    def clip(self, n, d):
        """只留 n·p <= d 的部分，斜坡切過牆面用。"""
        n, kept = np.asarray(n, float), []
        for f in self.faces:
            p, c, nn = f.p, f.c, f.n
            h = p @ n - d
            if (h <= 1e-9).all():
                kept.append(f)
                continue
            P, C, N = [], [], []
            for i in range(len(p)):
                j = (i + 1) % len(p)
                if h[i] <= 1e-9:
                    P.append(p[i]); C.append(c[i]); N.append(nn[i])
                if (h[i] <= 1e-9) != (h[j] <= 1e-9) and abs(h[i]) > 1e-9 and abs(h[j]) > 1e-9:
                    k = h[i] / (h[i] - h[j])
                    P.append(p[i] + (p[j] - p[i]) * k); C.append(c[i] + (c[j] - c[i]) * k); N.append(nn[i])
            if len(P) > 2:
                kept.append(Face(np.array(P), np.array(C), np.array(N), f.ao))
        self.faces = kept

    def prism(self, profile, half, c, axes, at=(0, 0, 0), ao=1.0):
        """側面輪廓（第一、二軸上的點，凸多邊形）往第三軸兩邊各伸 half。"""
        m, at = np.array(axes, float), np.asarray(at, float)
        a, b = ([np.array((u, v, k)) @ m + at for u, v in profile] for k in (-half, half))
        mid = sum(a + b) / (2 * len(a))
        self.face(a, c, -m[2], ao=ao)
        self.face(b, c, m[2], ao=ao)
        for i in range(len(a)):
            j = (i + 1) % len(a)
            self.face([a[i], a[j], b[j], b[i]], c, (a[i] + b[j]) / 2 - mid, ao=ao)

    # ---- 輸出 ----

    def triangles(self):
        """(n×3×3 座標, n×3×3 法線, n×3×3 顏色)"""
        P, N, C = [], [], []
        for f in self.faces:
            p, c, n = f.p, f.c, f.n
            k = len(p)
            if k == 4 and np.linalg.norm(p[0] - p[2]) > np.linalg.norm(p[1] - p[3]) + 1e-9:      # 切短的那條對角線
                p, c, n = np.roll(p, -1, 0), np.roll(c, -1, 0), np.roll(n, -1, 0)
            for i in range(1, k - 1):
                ix = [0, i, i + 1]
                P.append(p[ix]); N.append(n[ix]); C.append(c[ix])
        return np.array(P), np.array(N), np.clip(np.array(C), 0, 1)

    @property
    def count(self):
        return sum(len(f.p) - 2 for f in self.faces)


# ---------------------------------------------------------------- 環境遮蔽

def _rays(n, seed=1):
    """半球上照餘弦分布的方向，z 是法線。"""
    r = random.Random(seed)
    out = []
    for i in range(n):
        u, a = (i + r.random()) / n, math.tau * (i * .618034 + r.random() * .15)
        s = math.sqrt(u)
        out.append((s * math.cos(a), s * math.sin(a), math.sqrt(1 - u)))
    return np.array(out)


FLAT = -1      # Face.ao 填這個：貼在面上的黑色小片（遠看的孔），不算遮蔽，也不擋別人的光，不然孔旁邊整塊牆會變暗


def shade(mesh, around=(), near=1.6, far=14.0, dim=.62, deep=.42, rays=72, ground=True, fixed=None):
    """把環境遮蔽乘進顏色。near 公尺內的遮蔽讓縫隙和牆腳變暗；far 是看不看得到天，讓門洞和屋簷下變暗。
    around 是鄰居（只擋光）；fixed(點, 法線) 回傳接縫上規定的遮蔽，兩邊的零件才會一樣。
    每個角量三個地方再平均，由角往面的中間各挪一點：大塊的面只有四個角，只量角上，牆角的暗會拖得太長。"""
    solid = Mesh()
    solid.faces = [f for f in mesh.faces if f.ao != FLAT]
    tris = [solid.triangles()[0]] + [o.triangles()[0] if isinstance(o, Mesh) else o for o in around]
    if ground:
        g = 60.0
        tris.append(np.array([[(-g, 0, -g), (-g, 0, g), (g, 0, g)], [(-g, 0, -g), (g, 0, g), (g, 0, -g)]], float))
    v = np.concatenate(tris).reshape(-1, 3)
    tree = BVHTree.FromPolygons(v.tolist(), np.arange(len(v)).reshape(-1, 3).tolist())
    dirs, done = _rays(rays), {}

    def at(q, mid, flat):
        """一個角看得到多少天。"""
        key = tuple(np.round(q, 3)) + tuple(np.round(flat, 2)) + tuple(np.round(unit(mid - q), 1))
        if key not in done:
            f = fixed(q, flat) if fixed else None
            if f is None:
                x = unit(np.cross(flat, (0, 1, 0) if abs(flat[1]) < .9 else (1, 0, 0)))
                a, b, turned = 0.0, 0.0, dirs @ np.array((x, np.cross(flat, x), flat))
                for i, part in enumerate((.05, .2, .45)):
                    eye = (q + (mid - q) * part + flat * .012).tolist()
                    for d in turned[i::3]:
                        hit = tree.ray_cast(eye, d.tolist(), far)
                        if hit[0] is not None:
                            a += max(0.0, 1 - hit[3] / near)
                            b += 1 - (hit[3] / far) ** 2 if d[1] > -.2 else 0
                f = (1 - dim * min(1, a / rays * 1.25)) * (1 - deep * b / rays)
            done[key] = f
        return done[key]

    for f in mesh.faces:
        if f.ao <= 0:
            continue
        flat = unit(f.n.sum(0))
        ring, w = (f.p, np.eye(len(f.p))) if f.link is None else f.link
        k = w @ np.array([at(q, ring.mean(0), flat) for q in ring])
        f.c = f.c * (1 - f.ao * (1 - k))[:, None]
    return mesh


# ---------------------------------------------------------------- 夯土牆

class Level:
    """一級城牆的共用數字：走道高 H、版築每一層的高度和深淺。牆、城門、敵樓都用同一份，接縫才對得上。"""
    BASE, TOP, LOW = 4.0, 3.0, .5             # 牆腳、走道處的半寬；垛口缺口和內側矮欄的高
    HIGH = 1.4                                # 女牆高
    FOOT = -1.0                               # 往地下多伸，地不平才不會露縫
    DOOR = 4.4                                # 一定有一條層線的高度：城門的洞開到這裡
    STEP = .05                                # 每一版頂上往內退的小臺

    def __init__(self, n):
        self.n, self.H = n, {1: 5.0, 2: 7.5, 3: 10.0}[n]
        r = random.Random(77 + n)
        self.edges, self.door = [0.0], 0
        for top in (self.DOOR, self.H):       # 每層 20 到 40 公分，厚薄不一；都城高，層也厚一點
            a = self.edges[-1]
            w = [r.uniform(.72, 1.35) for _ in range(max(1, round((top - a) / (.29 if n < 3 else .345))))]
            for q in np.cumsum(w)[:-1]:
                self.edges.append(round(a + (top - a) * q / sum(w), 3))
            self.edges.append(top)
            self.door = self.door or len(self.edges) - 1
        self.lifts = len(self.edges) - 1
        self.group, i = [], 0                 # 四五層合成一版，版與版之間才退一階
        while i < self.lifts:
            k = r.choice((4, 4, 5))
            k = self.lifts - i if self.lifts - i - k < 3 else k
            self.group.append((i, i + k))
            i += k
        self.low, self.high = {}, {}          # 每層下緣、上緣在斜面上的位置（0 是牆腳，1 是走道）
        for a, b in self.group:
            y0, y1 = self.edges[a], self.edges[b]
            t0, t1 = y0 / self.H, y1 / self.H - (0 if b == self.lifts else self.STEP)
            for i in range(a, b):
                self.low[i], self.high[i] = (t0 + (t1 - t0) * (self.edges[k] - y0) / (y1 - y0) for k in (i, i + 1))
        self.tint, last = [], 0.0
        for a, b in self.group:               # 每一版的土色不同，版裡相鄰兩層也要分得出來
            base, warm = r.uniform(-.03, .03), r.uniform(-1, 1)
            for i in range(a, b):
                t = r.uniform(-1, 1)
                while abs(t - last) < .6:
                    t = r.uniform(-1, 1)
                last = t
                self.tint.append((.93 + .07 * i / (self.lifts - 1) + base + .04 * t) * np.array((1 + .016 * warm, 1.0, 1 - .028 * warm)))

    def rows(self, lod):
        """由下往上每一條要畫的層：(下緣的層線、上緣的層線、第幾版)。中距離兩三層併一條（都城高，一版併一條），遠看只剩兩條。"""
        if lod == 0:
            return [(i, i + 1, g) for g, (a, b) in enumerate(self.group) for i in range(a, b)]
        d, n = self.door, self.lifts
        if lod == 1:
            cut = sorted({0, n, d, *[k for a, b in self.group for k in ((a, (a + b) // 2) if self.n < 3 else (a,)) if abs(k - d) > 1]})
            return [(a, b, 0) for a, b in zip(cut, cut[1:])]
        return [(0, d, 0), (d, n, 0)]


def _noise(p, seed):
    """三維的平滑雜訊，-1 到 1。"""
    i = np.floor(p).astype(int)
    f = p - i
    f = f * f * (3 - 2 * f)
    v = 0.0
    for k in range(8):
        o = np.array((k & 1, k >> 1 & 1, k >> 2))
        h = int((i + o) @ (374761393, 668265263, 2147483647) + seed * 1274126177) & 0xffffffff
        h = (h ^ h >> 13) * 1274126177 & 0xffffffff
        v += ((h ^ h >> 16) & 0xffff) / 65535 * np.prod(np.where(o, f, 1 - f))
    return 2 * v - 1


def corners(path, cut=.16):
    """凸出來的轉角削掉一點。path 是 (底的 x,z, 頂的 x,z) 的清單，走法同 earth：外面在 (dz, -dx) 那一邊。"""
    out = [path[0]]
    for a, b, c in zip(path, path[1:], path[2:]):
        a, b, c = map(np.asarray, (a, b, c))
        u, w = a - b, c - b
        lu, lw = np.linalg.norm(u[:2]), np.linalg.norm(w[:2])
        if u[0] * w[1] - u[1] * w[0] > -.2 * lu * lw:
            out.append(tuple(b))
            continue
        out += [tuple(b + u / lu * min(cut, lu / 3)), tuple(b + w / lw * min(cut, lw / 3))]
    return out + [path[-1]]


def earth(m, lv, path, lod, seed, seams=(True, True), openings=(), holes=0.0, logs=0.0, plank=3.0, rough=.014, color=EARTH):
    """沿著 path 的夯土牆面，一版一版往上收。path 的每一點是 (底 x, 底 z, 頂 x, 頂 z)，沿 path 走時外面在 (dz, -dx) 那一邊。
    seams：兩頭是不是接縫（接縫上不能有凹凸，顏色只照層）。openings：[(路徑上的起點、終點（公尺，照底邊量）, 高)]，門洞。
    holes、logs：每塊版有夾棍孔、露出木樁的機會。"""
    path = np.array(path, float)
    seg = np.linalg.norm(np.diff(path[:, :2], axis=0), axis=1)
    at = np.r_[0, np.cumsum(seg)]
    whole = at[-1]
    r, dice, num = random.Random(f'{seed}'), random.Random(f'{seed}-h'), sum(map(ord, f'{seed}'))
    must = sorted({0.0, whole, *at, *[o[k] for o in openings for k in (0, 1)]})
    near = lambda s, xs: any(abs(s - x) < 1e-6 for x in xs)

    def point(s, t):
        """斜面上的一點和朝外的方向（水平）。s 是沿牆腳量的距離。"""
        k = min(max(int(np.searchsorted(at, s, 'right')) - 1, 0), len(seg) - 1)
        q = path[k] + (path[k + 1] - path[k]) * (s - at[k]) / seg[k]
        d = path[k + 1, :2] - path[k, :2]
        x, z = q[:2] + (q[2:] - q[:2]) * t
        return v3(x, lv.H * t, z), v3(d[1], 0, -d[0]) / np.linalg.norm(d)

    def joints(g, fine, y=0):
        """這一版的版縫：每塊約 plank 公尺，上下兩版錯開半塊；轉角和門洞邊一定有。"""
        out = []
        ends = must if lod < 2 or any(y < o[2] - 1e-6 for o in openings) else sorted({0.0, whole, *at})
        for a, b in zip(ends, ends[1:]):
            n = max(1, round((b - a) / plank)) if fine else max(1, round((b - a) / 5)) if lod == 1 else 1
            out.append(a)
            out += [a + (b - a) * (k + .5) / n for k in range(n)] if fine and n > 1 and g % 2 else [a + (b - a) * k / n for k in range(1, n)]
        return out + [whole]

    bump = {}

    def place(i, s, t, key):
        """第 i 條層線上的一點。近看才有凹凸，接縫、轉角、門洞邊和最頂上除外。"""
        p, n = point(s, t)
        p[1] = lv.edges[i]
        if lod == 0 and i < lv.lifts and not near(s, must):
            p += n * bump.setdefault((i, round(s, 3), key), r.uniform(-rough, rough))
        return p

    def stain(p, s):
        """風化的斑駁：大片的深淺，靠近接縫就沒有。"""
        f = min(1.0, *[abs(s - e) / 1.7 for e, on in zip((0, whole), seams) if on] or [1.0])
        return 1 + f * (.09 * _noise(p * (.5, .9, .5), num) + .06 * _noise(p * .2, num + 9))

    blocked = lambda a, b, y: any(o[0] - 1e-6 <= a and b <= o[1] + 1e-6 and y <= o[2] + 1e-6 for o in openings)
    # ---- 夾棍孔和木樁的位置：不論遠近都用同一份
    spots = {}
    for g, (i, _) in enumerate(lv.group):
        i, js = max(i, i + 1, key=lambda k: lv.edges[k + 1] - lv.edges[k]), joints(g, True)
        for a, b in zip(js, js[1:]):
            if b - a < .7 or g == 0 or seams[0] and a < 1e-6 or seams[1] and b > whole - 1e-6 or blocked(a, b, lv.edges[i + 1]):
                continue
            x, f = dice.random(), dice.uniform(.3, .7)
            if x < holes + logs:
                spots[i, round(a, 3)] = ('hole' if x < holes else 'log', a + (b - a) * f, dice.random())

    before = None
    for i, j, g in lv.rows(lod):
        s = joints(g, lod == 0, lv.edges[i])
        c = color * sum(lv.tint[i:j]) / (j - i)
        first, last = lod == 0 and i == lv.group[g][0], lod == 0 and j == lv.group[g][1]
        t0, t1 = (lv.low[i], lv.high[i]) if lod == 0 else (lv.edges[i] / lv.H, lv.edges[j] / lv.H)
        if i == 0:
            low = [point(x, lv.FOOT / lv.H)[0] for x in s]
        else:
            low = [place(i, x, t0, 'low' if first else 'mid') for x in s]
        high = [place(j, x, t1, 'high' if last else 'mid') for x in s]
        if first and before is not None:          # 下面那一版頂上的小臺
            for a, b in zip(must, must[1:]):
                if not blocked(a, b, lv.edges[i]):
                    A, B = ([q for x, q in zip(*w) if a - 1e-6 <= x <= b + 1e-6] for w in (before, (s, low)))
                    m.strip(A, B, c, (0, 1, 0), ca=c * 1.08, cb=c * .95)
        for k, (u, w) in enumerate(zip(s, s[1:])):
            if blocked(u, w, lv.edges[j]):
                continue
            a, b, d, e = low[k], low[k + 1], high[k + 1], high[k]
            out, foot = point((u + w) / 2, .5)[1] + v3(0, .1, 0), .9 if i == 0 else 1
            col = [c * foot * stain(a, u), c * foot * stain(b, w), c * stain(d, w), c * stain(e, u)]      # 夯土的層是連續的，不分塊上色
            spot = spots.get((i, round(u, 3))) if lod == 0 else None
            if spot and spot[0] == 'hole' and lv.edges[i] < 4:
                _hole(m, a, b, d, e, col, out, (spot[1] - u) / (w - u))
            else:
                m.face([a, b, d, e], col, out)
                if spot and spot[0] == 'hole':   # 高的地方看不出深淺，畫一塊黑的就好
                    p, x, y, o = (a + b + d + e) / 4 + (b - a) * ((spot[1] - u) / (w - u) - .5), unit(b - a) * .075, unit(e - a) * .075, unit(out) * .012
                    m.face([p - x - y + o, p + x - y + o, p + x + y + o, p - x + y + o], EARTH * .3, out, ao=FLAT)
                elif spot:
                    f, o = (spot[1] - u) / (w - u), unit(out)
                    p = a + (b - a) * f + (e - a) * .5
                    m.rod(p - o * .1, p + o * (.1 + .09 * spot[2]), .07, WOOD * (.9 + .3 * spot[2]), 6, caps='b', ends=PALE * .72, turn=spot[2])
        if lod == 1:
            for (row, _), (kind, x, _) in spots.items():
                if i <= row < j and kind == 'hole':
                    p, o = point(x, (lv.edges[row] + lv.edges[row + 1]) / 2 / lv.H)
                    u, w, o = np.cross(o, (0, 1, 0)) * .08, v3(0, .08, 0), o * .025
                    m.face([p - u - w + o, p + u - w + o, p + u + w + o, p - u + w + o], EARTH * .32, o, ao=FLAT)
        before = s, high


def _hole(m, a, b, d, e, c, out, u):
    """牆面上一個拔掉夾棍留下的方孔，凹進去 22 公分。a、b 是下緣，d、e 是上緣，u 是孔在這塊版的哪裡。"""
    w, h = np.linalg.norm(b - a), np.linalg.norm(e - a)
    at = lambda u, v: (a + (b - a) * u) * (1 - v) + (e + (d - e) * u) * v
    hw, hh = .075 / w, .075 / h
    u0, u1, v0, v1 = u - hw, u + hw, .5 - hh, .5 + hh
    o, q = [a, b, d, e], [at(u0, v0), at(u1, v0), at(u1, v1), at(u0, v1)]
    W = np.array([((1 - u) * (1 - v), u * (1 - v), u * v, (1 - u) * v) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1), (u0, v0), (u1, v0), (u1, v1), (u0, v1))])
    col = W[4:] @ np.array(c)
    n, dark, mid = unit(out) * -.22, EARTH * .3, sum(q) / 4
    for i in range(4):
        k = (i + 1) % 4
        m.face([o[i], o[k], q[k], q[i]], [c[i], c[k], col[k], col[i]], out, link=(np.array(o), W[[i, k, 4 + k, 4 + i]]))
        m.face([q[i], q[k], q[k] + n, q[i] + n], [EARTH * .55, EARTH * .55, dark, dark], mid - (q[i] + q[k]) / 2, ao=0)
    m.face([p + n for p in q], dark * .8, out, ao=0)


# ---------------------------------------------------------------- 垛口、矮欄、走道

def parapet(m, lv, a, b, inward, pieces, lod, seed, closed=(False, False), seams=(False, False), slit=True, color=PLASTER):
    """從 a 到 b（走道高度、外緣的兩點）的女牆。inward 是往城內的方向；pieces 是 [(m 或 g, 長)]，加起來要等於全長。
    closed：兩頭要不要封（接縫和轉角不封）。seams：兩頭是不是接縫，接縫上的牆垛不加雜色。
    不封又不是接縫的那一頭頂著另一道女牆：牆垛順著那道牆的斜面和倒角多長一點，中間才不會有縫。"""
    a, b, n = np.asarray(a, float), np.asarray(b, float), unit(inward)
    r = random.Random(f'{seed}-p')
    L, T, up = np.linalg.norm(b - a), .5, v3(0, 1, 0)
    d = (b - a) / L
    P = lambda s, y, t: a + d * s + up * y + n * t
    low, s, N = lv.LOW, 0.0, len(pieces)
    if lod == 2:
        for t, o in ((0, -n), (T, n)):
            m.face([P(0, 0, t), P(L, 0, t), P(L, low, t), P(0, low, t)], [color * .9, color * .9, color * .97, color * .97], o)
        m.face([P(0, low, 0), P(L, low, 0), P(L, low, T), P(0, low, T)], color * 1.03, up)
        for on, x, o in ((closed[0], 0, -d), (closed[1], L, d)):
            if on:
                m.face([P(x, 0, 0), P(x, 0, T), P(x, low, T), P(x, low, 0)], color * .95, o)
        for i, (kind, wide) in enumerate(pieces):
            e = s + wide
            if kind == 'm':
                m.face([P(s, low, 0), P(e, low, 0), P(e, lv.HIGH, 0), P(s, lv.HIGH, 0)], color, -n)
                m.face([P(s, low, T), P(e, low, T), P(e, lv.HIGH, 0), P(s, lv.HIGH, 0)], color * 1.02, n + up)
                for x, o, hide in ((s, -d, i == 0 and not closed[0]), (e, d, i == N - 1 and not closed[1])):
                    if not hide:
                        m.face([P(x, low, 0), P(x, lv.HIGH, 0), P(x, low, T)], color, o)
            s = e
        return
    for i, (kind, wide) in enumerate(pieces):
        e = s + wide
        first, last = i == 0, i == N - 1
        plain = first and seams[0] or last and seams[1]
        c = color * (1 if plain else r.uniform(.95, 1.05))
        for t, o in ((0, -n), (T, n)):        # 下面那一段，每塊自己一片，點才對得上
            m.face([P(s, 0, t), P(e, 0, t), P(e, low, t), P(s, low, t)], [c * .9, c * .9, c * .97, c * .97], o)
        for on, x, o in ((first and closed[0], s, -d), (last and closed[1], e, d)):
            if on:
                m.face([P(x, 0, 0), P(x, 0, T), P(x, low, T), P(x, low, 0)], c * .95, o)
        if kind == 'g':
            m.face([P(s, low, 0), P(e, low, 0), P(e, low, T), P(s, low, T)], c * 1.03, up)
            s = e
            continue
        open0, open1 = first and not closed[0], last and not closed[1]
        hi = lv.HIGH + (r.uniform(-.03, .03) if lod == 0 and 0 < i < N - 1 else 0)
        k = .035 if lod == 0 else 0           # 往上收一點
        w0, w1 = (1 if not on else 0 if seam else -1 for on, seam in ((open0, seams[0]), (open1, seams[1])))
        s0, s1, t0, t1 = s + k * w0, e - k * w1, k, T - k
        lo = [P(s, low, 0), P(e, low, 0), P(e, low, T), P(s, low, T)]
        if lod == 0:
            ch, sh = .07, .07                 # 頂上四邊磨圓
            x0, x1 = s0 + sh * w0, s1 - sh * w1
            mid = [P(s0, hi - ch, t0), P(s1, hi - ch, t0), P(s1, hi - ch, t1), P(s0, hi - ch, t1)]
            top = [P(x0, hi, t0 + sh), P(x1, hi, t0 + sh), P(x1, hi, t1 - sh), P(x0, hi, t1 - sh)]
        else:
            mid = top = [P(s0, hi, t0), P(s1, hi, t0), P(s1, hi, t1), P(s0, hi, t1)]
        for x, y, o in ((0, 1, -n), (1, 2, d), (2, 3, n), (3, 0, -d)):
            if x == 1 and open1 or x == 3 and open0:
                continue
            m.face([lo[x], lo[y], mid[y], mid[x]], [c * .97, c * .97, c * 1.03, c * 1.03], o)
            if lod == 0:
                m.face([mid[x], mid[y], top[y], top[x]], c * 1.1, o + up)
        m.face(top, c * 1.07, up)
        if slit and wide > 1.1 and lod < 2:   # 牆垛中間的射孔
            y0, y1, h, z = low + .2, low + .52, .07, (s + e) / 2
            f = .012 if lod == 0 else .02
            lean = lambda y: k * (y - low) / (hi - low)
            for at, o, q in ((lambda y: lean(y) - f, -n, .3), (lambda y: T - lean(y) + f, n, .36)):
                if lod == 0 or q < .33:
                    m.face([P(z - h, y0, at(y0)), P(z + h, y0, at(y0)), P(z + h, y1, at(y1)), P(z - h, y1, at(y1))], EARTH * q, o, ao=FLAT)
        s = e
    assert abs(s - L) < 1e-6, (s, L)


def band(m, a, b, out, lod, joists=True, x=.04):
    """牆頂外緣的一道壓木，蓋住夯土和女牆的交界；近看有一排托樑的頭。a、b 是走道高度的外緣。"""
    a, b, o = np.asarray(a, float), np.asarray(b, float), unit(out)
    L, up = np.linalg.norm(b - a), v3(0, 1, 0)
    d, c = (b - a) / L, WOOD * 1.1
    P = lambda s, y, t: a + d * s + up * y + o * t
    y0, y1, back = -.17, 0.0, -.2
    if lod == 2:
        return
    m.face([P(0, y1, x), P(L, y1, x), P(L, y1, back), P(0, y1, back)], c * 1.08, up)
    m.face([P(0, y0, x), P(L, y0, x), P(L, y0, back), P(0, y0, back)], c * .8, -up)
    m.face([P(0, y0, x), P(L, y0, x), P(L, y1, x), P(0, y1, x)], c, o)
    if joists and lod == 0:
        n = max(1, round(L / 1.5))
        for i in range(n):
            s = (i + .5) * L / n
            m.beam(P(s, -.26, -.3), P(s, -.26, .17), .15, .17, WOOD * 1.02, skip='z', ends=PALE * .7)


def curb(m, lv, z0, z1, x0, x1, lod, closed=(False, False)):
    """走道內側的矮欄：夯土矮牆，上面壓一根橫木，下面一道邊木蓋住夯土的頂。x0 是城內那一邊。"""
    h, H, c = lv.LOW, lv.H, PLASTER * .95
    if lod == 2:
        m.box((x0, H, z0), (x1, H + h, z1), PLASTER * (.9, .84, .78), 'y' + ('' if closed[0] else 'z') + ('' if closed[1] else 'Z'))
        return
    k = h - .12
    for x, o in ((x0, -1), (x1, 1)):
        m.face([(x, H - .02, z0), (x, H - .02, z1), (x, H + k, z1), (x, H + k, z0)], [c * .9, c * .9, c, c], (o, 0, 0))
    for z, on, o in ((z0, closed[0], -1), (z1, closed[1], 1)):
        if on:
            m.face([(x0, H - .02, z), (x1, H - .02, z), (x1, H + k, z), (x0, H + k, z)], c, (0, 0, o))
    skip = ('' if closed[0] else 'z') + ('' if closed[1] else 'Z')
    e = .025 if lod == 0 else 0
    m.box((x0 - e, H + k, z0), (x1 + e, H + h, z1), WOOD * 1.12, skip + ('' if lod == 0 else 'y'), ends=PALE * .75)
    band(m, (x0, H, z0), (x0, H, z1), (-1, 0, 0), lod, joists=False)


def floor(m, y, xs, zs, color=PATH, seed=0, skip=(), worn=(-1.6, 1.4), rough=.03, seams=()):
    """走道的地面：格子，中間踩得亮。skip(x, z) 為真的格子不做；seams 是接縫的 z，靠著的格子不加雜色。"""
    r = random.Random(f'{seed}-f')
    for x0, x1 in zip(xs, xs[1:]):
        for z0, z1 in zip(zs, zs[1:]):
            x, z = (x0 + x1) / 2, (z0 + z1) / 2
            if skip and skip(x, z):
                continue
            k = 1.0 if any(abs(z0 - s) < 1e-6 or abs(z1 - s) < 1e-6 for s in seams) else 1 + r.uniform(-rough, rough)
            tone = lambda q: color * k * (1.05 if worn[0] <= q <= worn[1] else .97)
            m.face([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], [tone(x0), tone(x1), tone(x1), tone(x0)], (0, 1, 0))


def grid(a, b, n):
    return [a + (b - a) * i / n for i in range(n + 1)]
