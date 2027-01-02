"""大地圖的樹：槐、楊、松、竹四種立體樹，加上遠看用的板子圖。

    python3 art-source/realm/trees.py [輸出資料夾]

產生 realm-tree-{huai,yang,song,zhu}.bytes（WUZ6，跟城同一種檔，貼圖用自己的 realmtreeatlas.bytes），
以及 realmtree.bytes：原本那張面向鏡頭的板子圖，前四格換成這四種樹的樣子，遠近才接得起來；第五格的枯樹照舊。
葉子是一簇一簇的板子，明暗照整棵樹冠算，不照單片板子算，看起來才是一團葉子。全部自己畫，沒有用照片。
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw

from realm_core import SUN, Mesh, save, unit

HERE = os.path.dirname(os.path.abspath(__file__))
SIZE, CELL = 1024, 256
KINDS = ('huai', 'yang', 'song', 'zhu')
LEAF, EVER = 1, 5                                            # 頂點的種類：落葉的葉子（冬天 v 加半張圖換成枯枝）、常綠的葉子
CARD = {'huai': ((0, 0), (1, 0)), 'yang': ((2, 0), (3, 0)), 'song': ((0, 1), (1, 1)), 'zhu': ((2, 1), (3, 1))}      # 每種兩格，(第幾欄, 第幾排)
BARK = {'huai': 0, 'yang': 1, 'song': 2, 'zhu': 3}


# ---------------------------------------------------------------- 貼圖

def sprig(kind, seed, bare=False):
    """一簇枝葉。畫大四倍再縮小。"""
    r, n = random.Random(seed), CELL * 4
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    mid = n / 2

    def leaf(x, y, a, long, wide, c, fold=.8):
        """一片葉子：兩半深淺不同，中間一條脈。"""
        u, v = (math.cos(a), math.sin(a)), (-math.sin(a), math.cos(a))
        at = lambda t, s: (x + u[0] * long * t + v[0] * wide * s, y + u[1] * long * t + v[1] * wide * s)
        for side, k in ((1, 1.), (-1, fold)):
            d.polygon([at(0, 0), at(.25, .42 * side), at(.5, .5 * side), at(.78, .28 * side), at(1, 0)], fill=tuple(int(min(255, q * k)) for q in c) + (255,))

    def twig(x, y, a, long, w, deep, tips):
        for _ in range(4):
            X, Y = x + math.cos(a) * long / 4, y + math.sin(a) * long / 4
            d.line((x, y, X, Y), fill=(104, 90, 72, 255) if bare else (74, 62, 42, 255), width=max(2, int(w)))
            x, y, a = X, Y, a + r.uniform(-.2, .2)
            tips.append((x, y, a))
        if deep:
            for s in (-1, 0, 1):
                twig(x, y, a + s * r.uniform(.35, .7), long * r.uniform(.6, .8), w * .66, deep - 1, tips)
    tips = []
    if kind == 'zhu':
        for i in range(9):
            twig(mid + r.uniform(-.08, .08) * n, n * r.uniform(.12, .3), r.uniform(.25, 2.9), n * .34, 7, 0, tips)
        for i in range(210):
            x, y, a = r.choice(tips)
            g = r.uniform(.66, 1.12)
            leaf(x, y, math.pi / 2 + r.gauss(0, .55), n * r.uniform(.13, .22), n * .028, (118 * g, 142 * g, 58 * g))
    elif kind == 'song':
        for i in range(13):
            twig(mid, n * .62, -math.pi / 2 + (i - 6) * .3, n * r.uniform(.24, .40), 12, 0, tips)
        for i in range(190):                                   # 一束一束的松針
            x, y, a = r.choice(tips)
            g, turn = r.uniform(.55, 1.2), a + r.gauss(0, .5)
            for k in range(13):
                b, q = turn + (k - 6) * .2, n * r.uniform(.045, .09)
                d.line((x, y, x + math.cos(b) * q, y + math.sin(b) * q), fill=(int(72 * g), int(98 * g), int(52 * g), 255), width=5)
    else:
        for i in range(13 if bare else 8):
            twig(mid + r.uniform(-.03, .03) * n, mid + r.uniform(-.03, .03) * n, i * math.tau / (13 if bare else 8) + r.uniform(-.3, .3), n * (.17 if kind == 'huai' else .19) * r.uniform(.8, 1.1), 15 if bare else 9, 2 if bare else 1, tips)
        if not bare:
            big, wide, c = (.085, .05, (96, 118, 44)) if kind == 'huai' else (.078, .066, (122, 138, 62))
            for i in range(430):
                if i % 3:
                    x, y, a = r.choice(tips)
                    x, y = x + r.gauss(0, .03) * n, y + r.gauss(0, .03) * n
                else:
                    q, b = math.sqrt(r.random()) * .37, r.uniform(0, math.tau)
                    x, y = mid + math.cos(b) * q * n, mid + math.sin(b) * q * n
                g = (.52 + .6 * i / 430) * r.uniform(.84, 1.14)
                leaf(x, y, r.uniform(0, math.tau), n * big * r.uniform(.75, 1.2), n * wide, (c[0] * g * r.uniform(.9, 1.12), c[1] * g, c[2] * g))
    a = np.asarray(im, float) / 255
    p = np.concatenate((a[..., :3] * a[..., 3:], a[..., 3:]), 2).reshape(CELL, 4, CELL, 4, 4).mean((1, 3))
    p[..., :3] /= np.maximum(p[..., 3:], 1e-6)
    return p[::-1]                                            # 第一列是 v = 0，也就是下面


def spread(p):
    """透明的地方填附近葉子的顏色，縮小時才不會有黑邊。"""
    from scipy.ndimage import distance_transform_edt, gaussian_filter
    near = distance_transform_edt(p[..., 3] < .3, return_distances=False, return_indices=True)
    c = p[..., :3][tuple(near)]
    soft = np.stack([gaussian_filter(c[..., i], 12) for i in range(3)], 2)
    k = np.clip(p[..., 3:] * 3, 0, 1)
    return np.concatenate((c * k + soft * (1 - k), p[..., 3:]), 2)


def bark(kind, n=64):
    r = np.random.default_rng(BARK[kind])
    from scipy.ndimage import gaussian_filter
    noise = lambda a, b: (lambda q: (q - q.mean()) / q.std())(gaussian_filter(r.standard_normal((n, SIZE)), (a, b), mode='wrap'))
    if kind == 'zhu':                                         # 竹竿：v 是沿著竿，一節一節
        v = np.arange(n)[:, None] % 32
        c = np.array((.50, .56, .25)) * (1 + .06 * noise(6, 3))[..., None]
        return np.where((v < 3)[..., None], np.array((.66, .66, .46)), np.where((v == 3)[..., None], c * .55, c))
    base, deep, long, wide = {'huai': ((.36, .30, .23), .20, 9, 1.6), 'yang': ((.56, .54, .46), .13, 2, 7), 'song': ((.45, .29, .19), .22, 5, 4)}[kind]
    return np.array(base) * np.clip(1 + deep * noise(long, wide) + .07 * noise(1, 1), .35, 1.7)[..., None]


def atlas():
    a = np.zeros((SIZE, SIZE, 4))
    for kind, cells in CARD.items():
        for i, (x, y) in enumerate(cells):
            a[y * CELL:(y + 1) * CELL, x * CELL:(x + 1) * CELL] = spread(sprig(kind, 7 + i))
            if y == 0:
                a[(y + 2) * CELL:(y + 3) * CELL, x * CELL:(x + 1) * CELL] = spread(sprig(kind, 7 + i + 5 * x, True))
    for kind, i in BARK.items():
        a[768 + i * 64:832 + i * 64] = np.concatenate((bark(kind), np.ones((64, SIZE, 1))), 2)
    return (np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)


# ---------------------------------------------------------------- 樹

class Tree:
    def __init__(self, kind, seed):
        self.kind, self.r, self.m, self.clumps = kind, random.Random(seed), Mesh(), []      # clumps：(中心, 三個方向的半徑, 深淺)
        self.limbs, self.cards = [], []

    def shade(self, p, n, own=None):
        """p 這一點：看得到多少天、曬不曬得到太陽。把每一簇葉子當成會擋光的球。"""
        out = []
        for d in (SUN, np.array((0, 1., 0))):
            d = unit(np.array(d, float))
            thick = 0.
            for c, e, _ in self.clumps:
                a, b = (p - c) / e, d / e
                k = b @ b
                h, q = a @ b / k, (a @ b) ** 2 - k * (a @ a - 1)
                if q > 0:
                    thick += max(0., -h + math.sqrt(q) / k) - max(0., -h - math.sqrt(q) / k)
            out.append(math.exp(-thick * 1.3))
        return .68 + .32 * out[1] ** .6, .15 + .85 * out[0]

    def add(self, pts, normals, uv, tint, kind):
        pts, normals = np.array(pts, float), np.array([unit(np.array(q, float)) for q in normals])
        c = []
        for p, n in zip(pts, normals):
            sky, sun = self.shade(p, n)
            c.append((*(np.clip(np.array(tint) * sky, 0, 1)), sun))
        self.m.faces.append((pts, normals, np.array(uv, float), np.array(c), -1, False, kind))

    def limb(self, path, sides=5):
        """path：[(點, 半徑)]，接成一根漸細的枝。"""
        v0, rings = (768 + BARK[self.kind] * 64) / SIZE, []
        for i, (p, w) in enumerate(path):
            go = unit(np.array(path[min(i + 1, len(path) - 1)][0]) - np.array(path[max(i - 1, 0)][0]))
            x = unit(np.cross(go, (0, 0, 1) if abs(go[2]) < .8 else (1, 0, 0)))
            y = np.cross(go, x)
            rings.append([(np.array(p) + (x * math.cos(a) + y * math.sin(a)) * w, x * math.cos(a) + y * math.sin(a)) for a in (math.tau * k / sides for k in range(sides))])
        for i in range(len(rings) - 1):
            for k in range(sides):
                q = [rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k]]
                u = [(k / sides, v0 + .004), ((k + 1) / sides, v0 + .004), ((k + 1) / sides, v0 + .058), (k / sides, v0 + .058)]
                if np.cross(q[1][0] - q[0][0], q[2][0] - q[0][0]) @ q[0][1] < 0:
                    q, u = q[::-1], u[::-1]
                self.add([a for a, _ in q], [b for _, b in q], u, (.92, .92, .92), 0)

    def card(self, at, x, y, normal, tint, which):
        """一片葉子的板子。x、y 是半寬和半高的向量；normal 由位置決定。"""
        cx, cy = CARD[self.kind][which % 2]
        q = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
        pts = [at + x * a + y * b for a, b in q]
        uv = [((cx + .5 + .495 * a) / 4, (cy + .5 + .495 * b) / 4) for a, b in q]
        if np.cross(pts[1] - pts[0], pts[2] - pts[0]) @ normal(at) < 0:
            pts, uv = pts[::-1], uv[::-1]
        self.add(pts, [normal(p) for p in pts], uv, tint, LEAF if self.kind in ('huai', 'yang') else EVER)

    def leaves(self, each, size, core, flat=0.):
        """每一簇撒 each 片板子，朝外斜著放。"""
        r = self.r
        for i, (c, e, tone) in enumerate(self.clumps):
            def normal(p):
                return unit(p - c) * .7 + unit((p - core) * (1, 1, 1)) * .55 + np.array((0, .25, 0))
            for k in range(each):
                h, a = 1 - 1.75 * (k + r.random()) / each, k * 2.399 + i + r.uniform(-.3, .3)
                d = np.array((math.sqrt(max(0, 1 - h * h)) * math.cos(a), h, math.sqrt(max(0, 1 - h * h)) * math.sin(a)))
                at = c + d * e * .62
                n = unit(d * (1, 1 + flat * 2, 1) + np.array([r.gauss(0, .35) for _ in range(3)]))
                x = unit(np.cross(n, (r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))))
                y = np.cross(n, x)
                s = size * r.uniform(.85, 1.15) * float(np.mean(e))
                t = tone * (.86 + .2 * max(0., h)) * r.uniform(.93, 1.07)
                self.card(at, x * s, y * s, normal, (t, t, t), k + i)


def v(*a):
    return np.array(a, float)


def huai(far):
    """槐：樹冠寬而圓，幾團葉子疊起來，底下看得到分岔的粗枝。高 3.3。"""
    t, r = Tree('huai', 4), random.Random(21)
    core = v(0, 2.0, 0)
    for i in range(6):
        a = i * math.tau / 6 + .3
        t.clumps.append((v(math.cos(a) * .88, 1.72 + .16 * (i % 2) + r.uniform(-.1, .1), math.sin(a) * .88), v(.60, .50, .60) * r.uniform(.9, 1.1), r.uniform(.86, 1.02)))
    for i in range(4):
        a = i * math.tau / 4 + .9
        t.clumps.append((v(math.cos(a) * .52, 2.38 + r.uniform(-.1, .1), math.sin(a) * .52), v(.58, .50, .58) * r.uniform(.92, 1.08), r.uniform(.9, 1.06)))
    t.clumps.append((v(.06, 2.72, -.05), v(.58, .48, .58), 1.04))
    t.limb([(v(0, -.1, 0), .15), (v(.03, .5, .02), .105), (v(-.02, 1.15, 0), .09)], 3 if far else 6)
    for i in range(0, 10, 3 if far else 1):
        c = t.clumps[i][0]
        t.limb([(v(-.02, .85 + .06 * (i % 5), 0), .055), (v(0, 1.25, 0) * .5 + c * .5 - (0, .18, 0), .036), (c, .014)], 3)
    t.leaves(3 if far else 20, 1.12 if far else .68, core)
    return t.m


def yang(far):
    """楊：直而高，樹冠像一支火炬。高 4。"""
    t, r = Tree('yang', 9), random.Random(5)
    core = v(0, 2.3, 0)
    for i in range(13):
        k = i / 12
        wide = .40 * math.sin(math.pi * min(1, .25 + k * .75)) ** .7 + .02
        a = i * 2.4
        t.clumps.append((v(math.cos(a) * wide, 1.05 + 2.35 * k, math.sin(a) * wide), v(.34, .62, .34) * (1.12 - .34 * k) * r.uniform(.92, 1.08), r.uniform(.9, 1.06)))
    t.limb([(v(0, -.1, 0), .11), (v(.02, 1.3, 0), .075), (v(0, 3.2, .02), .02)], 3 if far else 6)
    for i in range(0, 12, 4 if far else 2):
        c = t.clumps[i][0]
        t.limb([(v(0, c[1] - .45, 0), .034), (c * (.6, 1, .6) - (0, .18, 0), .024), (c, .01)], 3)
    t.leaves(3 if far else 18, 1.15 if far else .74, core)
    return t.m


def song(far):
    """油松：主幹有點歪，枝平平地伸出去，一層一層像雲片，頂是平的。高 3.6。"""
    t, r = Tree('song', 3), random.Random(8)
    core = v(0, 1.9, 0)
    bend = lambda y: v(.16 * math.sin(y * 1.15), y, .10 * math.sin(y * 1.6 + .5) - .05)
    for i in range(12):
        k = i / 11
        y, a = 1.28 + 1.95 * k, i * 2.4 + .5
        out = (1.02 - .62 * k) * (1 if i < 11 else .15) * r.uniform(.85, 1.1)
        t.clumps.append((bend(y) + v(math.cos(a) * out * .8, r.uniform(-.05, .05), math.sin(a) * out * .8), v(.58 - .1 * k, .17, .58 - .1 * k) * r.uniform(.92, 1.1), r.uniform(.84, 1.05)))
    t.limb([(bend(y) if y > 0 else v(0, -.1, 0), w) for y, w in ((0, .125), (.9, .095), (2.0, .07), (3.1, .03))], 3 if far else 6)
    for i in range(0, 11, 4 if far else 1):
        c = t.clumps[i][0]
        t.limb([(bend(c[1] - .22), .036), ((bend(c[1]) + c) / 2 - (0, .06, 0), .026), (c - (0, .05, 0), .012)], 3)
    t.leaves(3 if far else 17, 1.25 if far else .86, core, flat=1.6)
    return t.m


def zhu(far):
    """竹：一叢十二根，往外彎垂，葉子一把一把往下掛。高 3。"""
    t, r = Tree('zhu', 6), random.Random(14)
    m = 6 if far else 12
    culms = []
    for i in range(m):
        a, out = i * 2.4, .1 + .32 * math.sqrt(i / m)
        foot, go, high = v(math.cos(a) * out, -.05, math.sin(a) * out), v(math.cos(a), 0, math.sin(a)), r.uniform(2.5, 3.05)
        lean = r.uniform(.28, .62)
        culms.append([foot + go * lean * k ** 2.3 + v(0, high * (k - .10 * k ** 4), 0) for k in (0, .35, .7, 1)])
        t.clumps.append((culms[-1][2] * .5 + culms[-1][3] * .5 - (0, .25, 0), v(.34, .75, .34), 1))
    for path in culms:
        t.limb(list(zip(path, (.030, .028, .019, .006)))[:: 3 if far else 1], 3)
    core = v(0, 1.6, 0)
    each = 7 if far else 15
    for i, path in enumerate(culms):
        for k in range(each):
            f = .30 + .70 * (k + .5) / each
            j = min(2, int(f * 3))
            p = path[j] * (1 - (f * 3 - j)) + path[j + 1] * (f * 3 - j)
            a = k * 2.4 + i * 1.3
            side = v(math.cos(a), 0, math.sin(a))
            s = (.58 if far else .30) * r.uniform(.85, 1.15) * (1.1 - .35 * f)
            down = unit(v(0, 1, 0) - side * r.uniform(.2, .7))      # 板子上緣靠著竿，下緣往外垂
            t.card(p + side * s * .55 - down * s * .45, np.cross(down, side) * s, down * s, lambda q: unit(q - (path[2] + path[3]) / 2) * .5 + unit(q - core) * .7 + v(0, .3, 0), (1, 1, 1) * np.array(r.uniform(.84, 1.06)), k)
    return t.m


def models():
    return {f'realm-tree-{k}': (lambda far, f=globals()[k]: f(far)) for k in KINDS}


# ---------------------------------------------------------------- 遠看的板子圖

def picture(m, tex, n=256, up=4, pitch=22):
    """把一棵樹從前面稍微往下看，畫成一格：顏色＋透明、法線（x 右、y 上、z 朝鏡頭）。"""
    big = n * up
    c, s = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    right, high, front = v(1, 0, 0), v(0, c, s * -1), v(0, s, c)      # 鏡頭在南邊上方；世界 z 向北，所以朝鏡頭是 -z
    high, front = v(0, c, s), v(0, s, -c)
    pts = np.concatenate([f[0] for f in m.faces])
    x, y = pts @ right, pts @ high
    base = (v(0, 0, 0) @ high)
    k = min(.94 * big / (x.max() - x.min()), .94 * big / (y.max() - base))
    rgb, nor, depth = np.zeros((big, big, 4)), np.zeros((big, big, 3)), np.full((big, big), -1e9)
    X, Y = big / 2 - k * (x.max() + x.min()) / 2, big * .015 - base * k
    for p, no, uv, col, _, _, kind in m.faces:
        for a, b, e in ((0, 1, 2), (0, 2, 3)):
            q = np.array([(p[i] @ right * k + X, p[i] @ high * k + Y, p[i] @ front) for i in (a, b, e)])
            lo, hi = np.maximum(0, np.floor(q[:, :2].min(0)).astype(int)), np.minimum(big, np.ceil(q[:, :2].max(0)).astype(int) + 1)
            if (hi <= lo).any():
                continue
            gx, gy = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5)
            d = (q[1, 0] - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (q[1, 1] - q[0, 1])
            if abs(d) < 1e-6:
                continue
            w1 = ((gx - q[0, 0]) * (q[2, 1] - q[0, 1]) - (q[2, 0] - q[0, 0]) * (gy - q[0, 1])) / d
            w2 = ((q[1, 0] - q[0, 0]) * (gy - q[0, 1]) - (gx - q[0, 0]) * (q[1, 1] - q[0, 1])) / d
            w0 = 1 - w1 - w2
            z = w0 * q[0, 2] + w1 * q[1, 2] + w2 * q[2, 2]
            view = depth[lo[1]:hi[1], lo[0]:hi[0]]
            on = (w0 >= 0) & (w1 >= 0) & (w2 >= 0) & (z > view)
            if not on.any():
                continue
            mix = lambda r: w0[on][:, None] * r[a] + w1[on][:, None] * r[b] + w2[on][:, None] * r[e]
            t = mix(uv)
            g = tex[np.clip((t[:, 1] * SIZE).astype(int), 0, SIZE - 1), (t[:, 0] * SIZE).astype(int) % SIZE]
            see = g[:, 3] > .45
            iy, ix = np.nonzero(on)
            iy, ix = iy[see] + lo[1], ix[see] + lo[0]
            rgb[iy, ix] = np.c_[g[see, :3] * mix(col[:, :3])[see] * (.8 + .2 * mix(col[:, 3:])[see]), np.ones(see.sum())]
            o = mix(no)[see]
            nor[iy, ix] = np.c_[o @ right, o @ high, o @ front]
            depth[iy, ix] = z[on][see]
    nor /= np.maximum(np.linalg.norm(nor, axis=2), 1e-9)[..., None]
    small = lambda q: q.reshape(n, up, n, up, -1).mean((1, 3))
    a = small(rgb[..., 3:])
    return small(rgb[..., :3]) / np.maximum(a, 1e-6), small(nor) / np.maximum(a, 1e-6), a


def pair(m):
    """楊樹太瘦，一格站兩棵，林子才夠密。"""
    out = Mesh()
    for d in ((-.52, 0, .2), (.52, 0, -.2)):
        out.faces += [(p * ((-1, .86, 1) if d[0] > 0 else 1) + d, n * ((-1, 1, 1) if d[0] > 0 else 1), *rest) for p, n, *rest in m.faces]
    return out


def boards(tex):
    """realmtree.bytes：1280 × 512，五格，上半（第 0 列起）顏色、下半法線。第一列是圖的最上面。"""
    out = np.zeros((512, 1280, 4), np.uint8)
    out[:, 1024:] = np.array(Image.open(os.path.join(HERE, 'bare-tree.png')))      # 冬天的枯樹，tools/campaign/tree 畫的
    for i, kind in enumerate(('huai', 'yang', 'song', 'zhu')):
        c, n, a = picture(pair(yang(False)) if kind == 'yang' else globals()[kind](False), tex)
        c = c * (0.171 if kind == 'song' else 0.285) / float((c @ (.3, .6, .1) * a[..., 0]).sum() / a.sum())      # 平均明暗跟最早那張圖一樣，著色器的深淺是照它調的
        c, n = (spread(np.concatenate((q, a), 2))[..., :3] for q in (c, n))
        n /= np.maximum(np.linalg.norm(n, axis=2), 1e-6)[..., None]
        out[:256, i * 256:(i + 1) * 256] = (np.clip(np.concatenate((c, a), 2), 0, 1)[::-1] * 255 + .5).astype(np.uint8)
        out[256:, i * 256:(i + 1) * 256] = (np.clip(np.concatenate((n * .5 + .5, a), 2), 0, 1)[::-1] * 255 + .5).astype(np.uint8)
    return out


def main(out):
    """立體的樹現在沒用到，收在旁邊的 trees/，不跟遊戲打包；遊戲用的板子圖寫到 out。"""
    tex, spare = atlas(), os.path.join(HERE, 'trees')
    with open(os.path.join(spare, 'realmtreeatlas.bytes'), 'wb') as f:
        f.write(tex.tobytes())
    for name, make in models().items():
        print(name, save(os.path.join(spare, name + '.bytes'), [make(False), make(True)]), '個三角形')
    new = boards(tex / 255.)
    with open(os.path.join(out, 'realmtree.bytes'), 'wb') as f:
        f.write(new.tobytes())


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '../../Assets/Resources/Art'))
