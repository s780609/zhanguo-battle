"""大地圖每一種建設、每一級的景。名字是「種類+等級」，種類照 Works.cs 的編號。

公尺、z 向上，鏡頭都從南邊（-y）略高的地方看過去。等級越高，屋子越大、人和東西越多，一眼看得出差別。
"""
import math
import random

import numpy as np

from ink import hexed, noise, step

SCENES = {}


def scene(name, *levels):
    def add(f):
        for n in levels:
            SCENES[f'{name}{n}'] = f
        return f
    return add


# ---------------------------------------------------------------- 共用的

def shape(x, y, kind, at):
    """(x, y) 在一塊地裡面多深（公尺，外面是負的）。kind 是 o 圓、b 方。"""
    cx, cy, w, l = at
    if kind == 'o':
        return (1 - np.hypot((x - cx) / w, (y - cy) / l)) * min(w, l)
    return np.minimum(w / 2 - np.abs(x - cx), l / 2 - np.abs(y - cy))


def soil(s, bare=(), base=0xa98a5a, grass=0x6f8344, paths=(), extra=()):
    """地色：bare 裡的地方是踩實的黃土，其他長草。extra 是 (地方, 顏色, 邊有多糊)，一層一層疊上去。"""
    far, fine = noise(512, 512, 60, s.seed + 40), noise(512, 512, 16, s.seed + 41)

    def paint(x, y):
        i, j = (np.clip(((v + 64) * 4).astype(int), 0, 511) for v in (x, y))
        a, b = far[j, i], fine[j, i]
        d = np.full(x.shape, -99.0)
        for k, at in bare:
            d = np.maximum(d, shape(x, y, k, at))
        for (ax, ay), (bx, by), w in paths:
            t = np.clip(((x - ax) * (bx - ax) + (y - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
            d = np.maximum(d, w - np.hypot(x - ax - (bx - ax) * t, y - ay - (by - ay) * t))
        k = step(-1.2, 1.2, d + (a - .5) * 5 + (b - .5) * 2.5)
        c = hexed(grass) * (.72 + .6 * b)[..., None] * (1 - k)[..., None] + hexed(base) * (.76 + .5 * (.5 * a + .5 * b))[..., None] * k[..., None]
        for (kind, at), colour, soft in extra:
            q = step(-soft, soft, shape(x, y, kind, at) + (b - .5) * soft)
            c = c * (1 - q)[..., None] + hexed(colour) * (.8 + .4 * b)[..., None] * q[..., None]
        return c
    return paint


def view(s, at, look, lens=50, line=.30, sun=(232, 40), haze=None):
    s.light(az=sun[0], up=sun[1])
    s.camera(at, look, lens)
    d = math.dist(at, look)
    s.mood = {'line': line, 'haze': haze or (d * 1.45, d * 3.0)}


def grass(s, many, near, high=.4, keep=None):
    """草叢，near 是 (x0, x1, y0, y1)，keep(x, y) 說哪裡可以長。"""
    m = s.plain('grass', 0x66803a, vary=.5, scale=1.5)
    def at(r):
        x, y = r.uniform(near[0], near[1]), r.uniform(near[2], near[3])
        return (x, y, r.uniform(.5, 1.3)) if keep is None or keep(x, y) else None
    s.tufts(at, many, m, high, high * .6)


def crop(s, x0, x1, y0, y1, colour, high=.8, row=.8, gap=.45, ripe=False, turn=0):
    """一畦一畦的莊稼，沿著 x 一行一行。"""
    m = s.plain(f'crop{colour:x}', colour, vary=.35, scale=.8)
    spots = [(x, y) for y in np.arange(y0, y1, row) for x in np.arange(x0, x1, gap)]
    it = iter(spots)
    def at(r):
        x, y = next(it)
        return x + r.uniform(-.08, .08), y + r.uniform(-.08, .08), r.uniform(.85, 1.15)
    s.tufts(at, len(spots), m, high, high * (.35 if ripe else .5), 6)


def sack(s, x, y, z=0.0, k=1.0):
    m = s.plain('sack', 0xb79a63, bump=.4, scale=12)
    s.lathe(x, y, z + s.height(x, y), [(.05, 0), (.34 * k, .03), (.40 * k, .22 * k), (.36 * k, .5 * k), (.13 * k, .66 * k), (.10 * k, .72 * k), (.17 * k, .8 * k), (.02, .78 * k)], m, 12)


def jar(s, x, y, k=1.0, colour=0x7b4a30, z=0.0):
    m = s.plain(f'jar{colour:x}', colour, rough=.45)
    s.lathe(x, y, z + s.height(x, y), [(.02, 0), (.20 * k, .01), (.36 * k, .30 * k), (.38 * k, .52 * k), (.26 * k, .78 * k), (.17 * k, .84 * k), (.21 * k, .92 * k), (.15 * k, .92 * k), (.13 * k, .8 * k)], m)


def basket(s, x, y, fill, k=1.0, z=0.0):
    m = s.plain('basket', 0xa47f45, bump=.9, scale=20)
    z += s.height(x, y)
    s.lathe(x, y, z, [(.02, 0), (.30 * k, .01), (.42 * k, .34 * k), (.38 * k, .34 * k), (.36 * k, .26 * k)], m)
    s.lathe(x, y, z, [(.38 * k, .28 * k), (.24 * k, .40 * k), (.02, .46 * k)], s.plain(f'fill{fill:x}', fill, bump=1, scale=18))


def posts(s, pts, high, r=.09, mat=None):
    mat = mat or s.plain('wood', 0x6b4a30, bump=.4, scale=6)
    for x, y in pts:
        z = s.height(x, y)
        s.rod((x, y, z - .3), (x, y, z + high), r, mat)


def rail(s, pts, high=1.25, gaps=()):
    """木欄：柱子和兩道橫木。"""
    m = s.plain('wood', 0x6b4a30, bump=.4, scale=6)
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        if i in gaps:
            continue
        n = max(1, round(math.dist(a, b) / 2.2))
        line = [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(n + 1)]
        posts(s, line, high, .08, m)
        for h in (.5, .92):
            for p, q in zip(line, line[1:]):
                s.rod((*p, s.height(*p) + high * h), (*q, s.height(*q) + high * h), .05, m, 6)


def stake_wall(s, a, b, high=2.6, step_=.34):
    """木柵：一根挨一根、頭削尖。"""
    m = s.plain('stake', 0x7a5636, bump=.5, scale=5, vary=.4)
    n = int(math.dist(a, b) / step_)
    for i in range(n + 1):
        x, y = a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n
        h = high * s.rnd.uniform(.94, 1.06)
        s.rod((x, y, -.2), (x, y, h - .3), .15, m, 7)
        s.rod((x, y, h - .3), (x, y, h), .15, m, 7, .02)


def flag(s, x, y, high=6.0, colour=0xa82a1c, big=1.0, z=0.0, way=1):
    """直幅的旗，風往 way 那邊吹。"""
    m = s.plain(f'flag{colour:x}', colour, rough=.8, vary=.12)
    wood = s.plain('pole', 0x4a2f20)
    z += s.height(x, y)
    s.rod((x, y, z), (x, y, z + high), .06, wood)
    s.rod((x, y, z + high), (x, y, z + high + .35), .07, s.plain('gilt', 0xd1a548, rough=.35, metal=.8), 6, .01)
    w, l, n = 1.15 * big, 2.5 * big, 14
    v, f = [], []
    for i in range(n + 1):
        for j in range(n + 1):
            a, b = i / n, j / n
            v.append((x + way * (.06 + w * a), y + .16 * math.sin(a * 6 + b * 3) * (.3 + a) + .1 * b, z + high - .25 - l * b - .10 * a))
    for i in range(n):
        for j in range(n):
            k = i * (n + 1) + j
            f.append((k, k + 1, k + n + 2, k + n + 1))
    s.solid(v, f, m, 'flag', True).modifiers.new('s', 'SOLIDIFY').thickness = .02
    s.rod((x, y, z + high - .25), (x + way * w * 1.02, y, z + high - .3), .035, wood)


def spears(s, x, y, n=6, turn=0.0):
    """兵器架：一排戟斜靠在橫木上。"""
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    at = lambda u, v, z: (x + u * c - v * d, y + u * d + v * c, z)
    wood, pole, tip = s.plain('wood', 0x6b4a30), s.plain('shaft', 0x7c3322), s.plain('bronze', 0xb98a45, rough=.35, metal=.85)
    w = n * .32 / 2 + .15
    for u in (-w, w):
        s.rod(at(u, 0, 0), at(u, 0, 1.45), .07, wood)
        s.rod(at(u, .5, 0), at(u, 0, 1.2), .05, wood)
    for h in (.45, 1.35):
        s.rod(at(-w - .15, 0, h), at(w + .15, 0, h), .05, wood)
    for i in range(n):
        u = (i - (n - 1) / 2) * .32
        s.rod(at(u, -.35, 0), at(u, .12, 2.5), .03, pole, 6)
        s.rod(at(u, .12, 2.5), at(u, .17, 2.85), .055, tip, 5, .005)
        s.rod(at(u - .02, .11, 2.45), at(u + .34, .11, 2.52), .045, tip, 5, .01)


def stall(s, x, y, colour, goods, turn=0.0, w=3.2, l=2.0):
    """攤子：四根柱子撐一塊布篷，下面一張檯子擺貨。"""
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    at = lambda u, v, z=0.0: (x + u * c - v * d, y + u * d + v * c, z)
    wood = s.plain('wood', 0x6b4a30, bump=.4, scale=6)
    for u in (-w / 2, w / 2):
        s.rod(at(u, -l / 2), at(u, -l / 2, 2.15), .06, wood)
        s.rod(at(u, l / 2), at(u, l / 2, 2.75), .06, wood)
    e = .25
    s.cloth([at(-w / 2 - e, -l / 2 - .5, 2.05), at(w / 2 + e, -l / 2 - .5, 2.05), at(w / 2 + e, l / 2 + e, 2.85), at(-w / 2 - e, l / 2 + e, 2.85)], s.plain(f'awning{colour:x}', colour, vary=.15, scale=2), .16)
    s.box(*at(0, -l * .18)[:2], 0, w * .9, l * .42, .78, s.plain('bench', 0x80593a, bump=.3, scale=5), turn)
    n = len(goods)
    for i, g in enumerate(goods):
        p = at((i - (n - 1) / 2) * w * .84 / max(1, n), -l * .2)[:2]
        if g == 'silk':
            for k, q in enumerate((0xb5402c, 0x3f7f74, 0xd8b45a)):
                h = .88 + .17 * (k > 1)
                o = (k - .5) * .2 if k < 2 else 0
                s.rod(at((i - (n - 1) / 2) * w * .84 / n - .3, -l * .2 + o, h), at((i - (n - 1) / 2) * w * .84 / n + .3, -l * .2 + o, h), .10, s.plain(f'silk{q:x}', q, rough=.4, vary=.08), 12)
        elif isinstance(g, tuple):
            jar(s, *p, .62, g[0], .78)
        else:
            basket(s, *p, g, .72, .78)


def furnace(s, x, y, high=3.4, r=1.15, turn=-90.0):
    """煉爐：下粗上細的土爐，爐口火紅，爐頂冒煙。"""
    clay = s.plain('clay', 0x8a5a3c, bump=.7, scale=3, vary=.4)
    s.lathe(x, y, 0, [(r * 1.18, 0), (r * 1.12, .3), (r, high * .35), (r * .78, high * .75), (r * .66, high), (r * .46, high), (r * .44, high - .5)], clay, 26)
    for h in (.34, .68):
        q = r * (1.0 - .30 * (h - .3) / .5)
        s.lathe(x, y, high * h, [(q, 0), (q + .07, .03), (q + .07, .12), (q, .15)], s.plain('band', 0x5a3a28), 26)
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    fire = s.plain('fire', 0xff7a1c, emit=14, vary=.35, scale=5)
    s.box(x + c * r * .98, y + d * r * .98, .25, .30, .82, .72, s.plain('mouth', 0x3a241a), turn, .05)
    s.box(x + c * (r * .98 + .05), y + d * (r * .98 + .05), .33, .28, .60, .52, fire, turn, .04)
    s.lathe(x, y, high - .25, [(r * .44, 0), (.02, .1)], fire, 16)
    s.smoke.append((x, y, high + .2, 1.0))


def anvil(s, x, y, turn=0.0):
    iron = s.plain('iron', 0x4a4a50, rough=.4, metal=.7)
    s.lathe(x, y, 0, [(.34, 0), (.30, .5), (.02, .5)], s.plain('wood', 0x6b4a30), 12)
    s.box(x, y, .5, .75, .30, .22, iron, turn, .04)
    s.box(x - .05, y, .72, .7, .09, .035, s.plain('hot', 0xff8a30, emit=6, vary=.2), turn + 12, .01)


def ingots(s, x, y, rows=3, turn=0.0):
    m = s.plain('ingot', 0x55555c, rough=.45, metal=.6, vary=.3)
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    for r in range(rows):
        for i in range(rows + 1 - r):
            u = (i - (rows - r) / 2) * .34
            s.box(x + u * c, y + u * d, r * .18, .28, .75, .17, m, turn, .03)


def logs(s, x, y, rows=3, turn=0.0, long=3.4, r=.20):
    m, end = s.plain('log', 0x7d5735, bump=.8, scale=4, vary=.4), s.plain('cut', 0xcaa066)
    c, d = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    for k in range(rows):
        for i in range(rows + 1 - k):
            v = (i - (rows - k) / 2) * 2 * r
            px, py, z = x - v * d, y + v * c, r + k * r * 1.75
            a, b = (px - c * long / 2, py - d * long / 2, z), (px + c * long / 2, py + d * long / 2, z)
            s.rod(a, b, r * .97, m, 10)
            for e, q in ((a, -1), (b, 1)):
                s.rod(e, (e[0] + q * c * .02, e[1] + q * d * .02, e[2]), r * .9, end, 10)


def rank(s, kinds, x, y, cols, rows, dx=1.15, dy=1.35, turn=-90, skew=0.0):
    """一隊兵，排成 cols × rows。"""
    for j in range(rows):
        for i in range(cols):
            k = kinds[(i * 2 + j * 3) % len(kinds)]
            s.put(k, x + (i - (cols - 1) / 2) * dx + j * skew, y + j * dy, turn + s.rnd.uniform(-3, 3))


def low_wall(s, a, b, high=2.3, thick=.55):
    """夯土矮牆，上面蓋一道瓦。"""
    d = math.dist(a, b); t = math.degrees(math.atan2(b[1] - a[1], b[0] - a[0]))
    x, y = (a[0] + b[0]) / 2, (a[1] + b[1]) / 2
    s.box(x, y, 0, d, thick, high, s.plain('rammed', 0xb7925f, bump=.4, scale=2, vary=.25), t, .03)
    tile = s.plain('tile', 0x5d6470, rough=.7, vary=.2)
    c, q = math.cos(math.radians(t)), math.sin(math.radians(t))
    w, h = thick * .95, .42
    p = [(-d / 2 - .1, -w, high), (d / 2 + .1, -w, high), (d / 2 + .1, w, high), (-d / 2 - .1, w, high), (-d / 2 - .1, 0, high + h), (d / 2 + .1, 0, high + h)]
    s.solid([(x + u * c - v * q, y + u * q + v * c, z) for u, v, z in p], [(0, 1, 5, 4), (2, 3, 4, 5), (0, 4, 3), (1, 2, 5), (3, 2, 1, 0)], tile)


# ---------------------------------------------------------------- 城裡

FARMER = ('siege-housea',)


@scene('farm', 1, 2, 3)
def farm(s, n):
    """農田：一間茅屋兩畦苗、多幾畦和麥堆、一大片熟了的黍和瓦屋糧囤。"""
    young, rice, gold = 0x6f9a3c, 0x4f8f4a, 0xd9a73a
    beds = {1: [(-8, 0, -8.5, -2.5, young), (1.2, 9, -8.5, -2.5, rice)],
            2: [(-10, -1, -10, -5, gold), (.2, 10, -10, -5, young), (-10, -1, -3.8, 1, young), (.2, 10, -3.8, 1, rice)],
            3: [(-14, -3, -12, -7, gold), (-1.6, 12, -12, -7, gold), (-14, -3, -5.6, -.5, gold), (-1.6, 12, -5.6, -.5, rice), (-16, -6, 1, 5, young)]}[n]
    extra = [(('b', ((a + b) / 2, (c + d) / 2, b - a + .8, d - c + .6)), 0x6a4b2c, .35) for a, b, c, d, _ in beds]
    if n > 1:
        extra.append((('b', (0, -4.4 if n == 2 else -6.3, 40, .9)), 0x5f8f93, .15))
    s.ground(soil(s, [('o', (0, 7, 13, 5))], extra=extra), step=.25, size=60)
    for a, b, c, d, k in beds:
        crop(s, a, b, c, d, k, .95 if k == gold else .62, .62, .36, k == gold)
    rick = s.plain('straw', 0xc79f4c, bump=1, scale=9, vary=.35)
    stack = lambda x, y, k: s.lathe(x, y, 0, [(1.0 * k, 0), (1.15 * k, .9 * k), (.85 * k, 1.7 * k), (.12 * k, 2.6 * k), (.01, 2.7 * k)], rick, 22)
    if n == 1:
        s.put('siege-housea', -1, 5, -80); s.tree('huai', 7, 8, 7); s.tree('yang', -9, 10, 8); jar(s, 4.2, 3.2)
    elif n == 2:
        s.put('siege-housea', -5, 7, -82); s.put('siege-housea', 6, 8.5, -100); stack(.6, 5, 1); stack(2.4, 6.6, .8); s.tree('huai', 11, 12, 8); s.tree('yang', -12, 13, 9)
    else:
        s.put('siege-houseb', 1, 9, -88); s.put('siege-granary', 9, 6.5, -90); s.put('siege-granary', 13.4, 8, -90); s.put('siege-housea', -11, 9.5, -78)
        stack(-4.4, 5, 1.1); s.tree('huai', -6, 15, 10); s.tree('huai', 15, 15, 9); s.tree('yang', -17, 14, 11)
    grass(s, 500, (-16, 16, -14, 12), .35, lambda x, y: all(not (a - .5 < x < b + .5 and c - .5 < y < d + .5) for a, b, c, d, _ in beds) and y < 2.5)
    view(s, *{1: ((-7, -19.5, 9.5), (.3, .5, 1.1), 46), 2: ((-9, -23, 12), (.2, .6, 1), 46), 3: ((-11, -28, 15), (-.4, .6, 1.2), 46)}[n], line=.27)


@scene('camp', 1, 2, 3)
def camp(s, n):
    """兵營：木柵裡一間營房一伍兵、兩排兵和戰鼓、整隊操練和戰車。"""
    s.ground(soil(s, [('o', (0, 0, 22, 16))], 0xae8c5a))
    ji = [f'ji-qin-{i}' for i in range(3)]
    if n == 1:
        s.put('siege-housea', 2.2, 5.5, -84)
        rank(s, ji, -.6, -3.2, 4, 1, 1.5); spears(s, -5.6, 2.4, 6, 12); flag(s, 6.6, 1.4, 6.2)
        stake_wall(s, (-13, 10), (13, 10)); stake_wall(s, (-9.5, -1), (-13, 10))
        view(s, (-5.5, -14.5, 5.6), (.4, .6, 1.9), 44, .30)
    elif n == 2:
        s.put('siege-houseb', 1, 8.5, -88); rank(s, ji, .2, -3.2, 6, 2, 1.35, 1.7)
        s.put('siege-drum', -8, 1.6, -60, .8); spears(s, 7.4, 3.2, 7, -10); flag(s, -5.4, 4.4, 7.4); flag(s, 9.8, 4.8, 7.4)
        stake_wall(s, (-16, 13), (18, 13), 3); s.tree('song', 15, 17, 9)
        view(s, (-7.5, -17.5, 7.4), (.2, 1.4, 2.0), 44, .28)
    else:
        s.put('siege-hall', 0, 14, -90, .92); rank(s, ji, -4.2, -4.4, 7, 4, 1.25, 1.6); s.put('che-qin-0', 7.4, -1.6, -104); s.put('siege-drum', -12.8, 3.4, -60)
        for x in (-9, 9.5):
            flag(s, x, 6.2, 9.5, big=1.35, way=1 if x < 0 else -1)
        stake_wall(s, (-26, 22), (26, 22), 3.4); s.tree('song', 21, 26, 12); s.tree('song', -22, 27, 13)
        view(s, (-10, -23.5, 11.5), (-.3, 3.2, 2.4), 44, .26)


@scene('wall', 1, 2, 3)
def wall(s, n):
    """城牆：三級城門，兩邊接牆和敵樓。零件的尺寸見 docs/models.md。"""
    s.ground(soil(s, [], 0xab8a58, paths=[((0, 8), (-4, -60), 4.2)]), size=110)
    s.put(f'siege-gate{n}', 0, 0, -90)
    at = {-1: -10, 1: 10}
    for side in (-1, 1):
        x = side * 10
        for k, part in enumerate(['wall', 'tower', 'wall', 'wall', 'tower', 'wall', 'wall']):
            half = {'wall': 6, 'tower': 5}[part]
            x += side * half
            s.put(f'siege-{part}{n}', x, 0, -90)
            x += side * half
    if n > 1:
        s.tree('huai', -24, 16, 15); s.put('siege-hall', 22, 26, -90, 1.2)
    red = 0xa82a1c
    top = {1: 5, 2: 7.5, 3: 10}[n]
    if n > 1:
        for x in (-8.9, 8.9):
            flag(s, x, -1.5, 6.5, red, 1.25, z=top, way=1 if x < 0 else 1)
    else:
        for x in (-4.6, 4.6):
            flag(s, x, -3, 5.5, red, 1.1, z=5)
    ji = [f'ji-qin-{i}' for i in range(3)]
    rank(s, ji, -5.6, -8.4, 2, 2 if n > 1 else 1, 1.4, 1.8); rank(s, ji, 5.4, -8.4, 2, 2 if n > 1 else 1, 1.4, 1.8)
    grass(s, 260, (-30, 30, -24, -7), .55, lambda x, y: abs(x + 1) > 5.5)
    view(s, *{1: ((-13, -30, 8.6), (.6, 0, 3.8), 44), 2: ((-16, -36, 11), (1, 0, 6.2), 42), 3: ((-20, -44, 13.5), (1.4, 0, 8.8), 41)}[n], line=.34)


@scene('smith', 1, 2, 3)
def smith(s, n):
    """冶鐵坊：一座爐、兩座爐加作坊、三座大爐成排。"""
    s.ground(soil(s, [('o', (0, 0, 20, 14))], 0x86694a, extra=[(('o', (-1, -1.5, 7, 4)), 0x5b4636, 1.5)]))
    if n == 1:
        s.put('siege-housea', 3.4, 5.2, -82); furnace(s, -2.6, 1.6, 3.3, 1.15); anvil(s, .6, -2, 15); ingots(s, 3.4, -1.6, 2, 20); jar(s, 2.0, 1.2, 1.1); logs(s, -6.4, 4, 2, 8, 2.6)
        view(s, (-3.8, -11.4, 4.4), (.0, .8, 1.55), 43, .26)
    elif n == 2:
        s.put('siege-houseb', 1.5, 7.4, -88); furnace(s, -5.2, 1.8, 3.9, 1.3); furnace(s, 5.4, 2, 3.9, 1.3); anvil(s, -1.6, -1.8, 15); anvil(s, 1.6, -2.6, -20); ingots(s, 4.6, -2.6, 3, 10); spears(s, -.2, 3.0, 7); jar(s, -3, -.6, 1.2); logs(s, -9.5, 4, 3, 4, 3)
        view(s, (-5, -14.6, 5.9), (0, 1.3, 1.9), 44, .25)
    else:
        s.put('siege-hall', 0, 14, -90, .78)
        for x in (-6.9, .2, 7.4):
            furnace(s, x, 4, 5.2, 1.65)
        for x, y, t in ((-5, -2.2, 10), (-1.6, -3, -15), (1.9, -2.2, 12), (5, -3.2, -8)):
            anvil(s, x, y, t)
        ingots(s, 9, -1.6, 4, 15); spears(s, -3.8, 1.2, 7); spears(s, 3.9, 1.2, 7); logs(s, -11.4, 0, 3, 75, 3.6); jar(s, -7.4, -.4, 1.3); jar(s, 7, .6, 1.3)
        view(s, (-7, -18.4, 7.6), (0, 2.6, 2.5), 44, .22)


@scene('market', 1, 2, 3)
def market(s, n):
    """市：兩個攤子、四個攤子和店、市樓前滿街的攤子和車。"""
    red, blue, buff, green = 0xa83a28, 0x3b6f86, 0xcdb384, 0x5d8158
    corn, beans, fruit, pots = 0xd6a63a, 0x6e7f3a, 0xb8452a, (0x7b4a30,)
    s.ground(soil(s, [('o', (0, 0, 24, 18))], 0xb0905f))
    if n == 1:
        s.put('siege-housea', 1, 7, -88); stall(s, -2.6, -.4, red, [corn, pots, fruit], 6); stall(s, 2.6, .2, buff, ['silk', beans], -8)
        for x, y, f in ((-4.4, -2.8, corn), (-3.3, -3.2, fruit), (.3, -2.5, beans)):
            basket(s, x, y, f, 1.2)
        jar(s, 4.6, -2.2, 1.2); jar(s, 5.5, -1.7, .9, 0x5a5f58); s.tree('huai', -8, 8, 8)
        view(s, (-4, -12.4, 5.4), (.1, .3, 1.5), 42, .28)
    elif n == 2:
        s.put('siege-houseb', 0, 9.5, -90)
        for x, y, c, g, t in ((-5.6, .6, red, [corn, pots, fruit], 8), (-1.8, 3.4, blue, ['silk', 'silk'], 0), (2.5, 3.2, buff, [pots, pots, pots], 0), (6, .2, green, [beans, corn], -10)):
            stall(s, x, y, c, g, t)
        s.put('siege-laddercart', -.2, -2.4, 196, .62)
        for i in range(5):
            sack(s, -1.3 + i * .55, -2.4 + (i % 2) * .5, .72)
        for x, y, f in ((4, -3.4, fruit), (5.1, -3.0, corn), (-5.6, -3.0, beans), (-4.5, -3.5, fruit)):
            basket(s, x, y, f, 1.25)
        jar(s, 7.4, -2.4, 1.3); flag(s, 9.2, 4, 7, blue)
        view(s, (-5.8, -16.4, 7.8), (.1, 1.2, 1.6), 43, .25)
    else:
        s.put('siege-hall', 0, 19, -90, 1.0); s.put('siege-houseb', -15, 9, -50); s.put('siege-houseb', 15, 9, -130)
        for i, (x, y, c, g, t) in enumerate(((-8.2, 2, red, [corn, pots, fruit], 18), (-7.2, 6.4, blue, ['silk', 'silk'], 14), (-3, 9, buff, [pots, pots, pots], 4), (3, 9, red, [corn, beans], -4), (7.2, 6.4, green, [beans, corn, fruit], -14), (8.2, 2, blue, ['silk', pots], -18), (-4.4, -2.4, green, [fruit, corn, beans], 6), (4.6, -2.4, buff, ['silk', 'silk'], -6))):
            stall(s, x, y, c, g, t)
        s.put('che-qin-0', .2, 1.6, -96)
        for x, y, f in ((-1.5, -4.4, fruit), (-.4, -4.9, corn), (1.0, -4.4, beans), (7.4, -4.2, fruit)):
            basket(s, x, y, f, 1.35)
        jar(s, -7.4, -3.6, 1.4); jar(s, -8.5, -3, 1.1, 0x5a5f58); flag(s, -5.4, 13, 11, blue, 1.4); flag(s, 5.4, 13, 11, red, 1.4)
        view(s, (-8, -22, 12.5), (0, 4, 1.9), 43, .22)


@scene('stable', 1, 2)
def stable(s, n):
    """馬廄：一排馬棚兩匹馬、兩排馬棚和一群馬。"""
    s.ground(soil(s, [('o', (0, 1, 18, 8))], 0xa68557))
    straw = s.plain('straw', 0xc79f4c, bump=1, scale=9, vary=.35)
    heap = lambda x, y, k: s.lathe(x, y, 0, [(1.1 * k, 0), (.95 * k, .5 * k), (.5 * k, 1.0 * k), (.02, 1.2 * k)], straw, 20)
    trough = lambda x, y, t: s.box(x, y, .1, 2.6, .6, .5, s.plain('trough', 0x6a4a30, bump=.4), t, .05)
    if n == 1:
        s.put('siege-houseb', 1, 6.4, -88, .95)
        s.put('horse-qin', -2.4, -.8, -20); s.put('horse-zhao', 2.6, .4, 200); heap(5.2, -1.4, .9); trough(-.2, 1.8, 0)
        rail(s, [(-7.5, 4), (-7.5, -3.6), (7.5, -3.6), (7.5, 4)], 1.05)
        view(s, (-4, -11.4, 3.9), (.3, .6, 1.55), 45, .26)
    else:
        s.put('siege-houseb', -6, 10.5, -84); s.put('siege-houseb', 8.4, 10.5, -96)
        for x, y, t, k in ((-6, 1.6, -25, 'qin'), (-2.6, -.4, 165, 'zhao'), (1.2, 2.2, -10, 'qi'), (4.4, -.6, 200, 'qin'), (7.2, 2.4, -35, 'zhao'), (-.6, 5.0, 185, 'qin')):
            s.put(f'horse-{k}', x, y, t)
        s.put('qi-zhao-0', -8.4, -5.6, -14); heap(9.6, -.4, 1.1); heap(2.8, 5.6, .9); trough(-4, 4.4, 0)
        rail(s, [(-11.5, 6), (-11.5, -3), (11.5, -3), (11.5, 6)], 1.2); s.tree('huai', -14, 16, 11); s.tree('yang', 16, 16, 12)
        view(s, (-7.4, -18.5, 8), (-.2, 1.5, 1.7), 44, .25)
    grass(s, 420, (-14, 14, -14, -3.6), .5)


@scene('office', 1, 2, 3)
def office(s, n):
    """官署：土牆裡一間瓦屋、有臺基的大堂、前堂後樓加兩廂和旗。"""
    s.ground(soil(s, [('b', (0, 0, 34, 30))], 0xb79766))
    guard = [f'ji-qin-{i}' for i in range(3)]
    if n == 1:
        s.put('siege-houseb', 0, 4, -90); low_wall(s, (-9, -3), (-2.6, -3)); low_wall(s, (2.6, -3), (9, -3)); low_wall(s, (-9, -3), (-9, 9)); low_wall(s, (9, -3), (9, 9))
        posts(s, [(-2.4, -3), (2.4, -3)], 3.4, .17, s.plain('red', 0x93301f)); s.put(guard[0], -3.2, -4.3, -90); s.put(guard[1], 3.2, -4.3, -90)
        s.box(0, -3, 3.2, 5.6, .24, .3, s.plain('red', 0x93301f), 0, .03); s.tree('huai', 7, 11, 8)
        view(s, (-6, -17, 7.4), (.1, .7, 1.9), 43, .30)
    elif n == 2:
        s.put('siege-hall', 0, 5, -90); rank(s, guard, -4.4, -7.6, 2, 1, 1.4); rank(s, guard, 4.4, -7.6, 2, 1, 1.4)
        flag(s, -8.6, -4.6, 8, big=1.25); flag(s, 9.4, -4.6, 8, big=1.25, way=-1); s.tree('song', -17, 10, 11); s.tree('song', 18, 11, 12)
        s.lathe(0, -7.6, 0, [(.3, 0), (.75, .5), (.95, 1.0), (.85, 1.0), (.6, .6)], s.plain('bronze', 0xb98a45, rough=.35, metal=.85), 20)
        view(s, (-9.5, -25.5, 8.8), (.2, 2, 3.5), 44, .28)
    else:
        s.put('siege-hall', 0, 2, -90, 1.0); s.put('siege-gate3', 0, 30, -90, 1.15, z=-2); s.put('siege-hall', -25, 5, -35, .7); s.put('siege-hall', 25, 5, -145, .7)
        rank(s, guard, -5.4, -11, 3, 2, 1.4, 1.7); rank(s, guard, 5.4, -11, 3, 2, 1.4, 1.7)
        for x in (-11, 11):
            flag(s, x, -7.5, 10.5, big=1.6, way=1 if x < 0 else -1)
        for x in (-2.6, 2.6):
            s.lathe(x, -10.6, 0, [(.35, 0), (.85, .5), (1.1, 1.15), (1.0, 1.15), (.7, .7)], s.plain('bronze', 0xb98a45, rough=.35, metal=.85), 20)
        s.tree('song', -19, 18, 15); s.tree('song', 20, 18, 16)
        view(s, (-15, -36, 16), (0, 5, 6), 42, .30)


@scene('barn', 1, 2)
def barn(s, n):
    """糧倉：兩座圓倉、一排圓倉和倉房、運糧的車。"""
    s.ground(soil(s, [('o', (0, 0, 22, 14))], 0xb2925c))
    if n == 1:
        s.put('siege-granary', -2.7, 2.2, -70); s.put('siege-granary', 3, 3.4, -100)
        for i in range(7):
            sack(s, -.9 + (i % 4) * .78, -1.4 + (i // 4) * .7, 0, 1.15)
        sack(s, 0, -1.1, .62, 1.05); basket(s, 3.7, -1.5, 0xd6a63a, 1.5); basket(s, -4.4, -1.5, 0xd6a63a, 1.3); s.tree('huai', 8, 11, 8)
        view(s, (-3.8, -11.4, 4.6), (.2, .9, 1.6), 44, .28)
    else:
        s.put('siege-houseb', 0, 13, -90, 1.1)
        for x, y in ((-9.5, 5), (-3.3, 6.2), (3.3, 6.2), (9.5, 5)):
            s.put('siege-granary', x, y, -90 + x * 2, 1.15)
        s.put('siege-laddercart', -1.2, -1.6, 190, .72)
        for i in range(8):
            sack(s, -2.9 + (i % 5) * .75, -1.8 + (i // 5) * .6, .82)
        for i in range(8):
            sack(s, 4.2 + (i % 4) * .8, -2.2 + (i // 4) * .75, 0, 1.15)
        for i in range(3):
            sack(s, 4.6 + i * .8, -1.9, .62, 1.05)
        basket(s, -6.8, -2, 0xd6a63a, 1.6); basket(s, -5.4, -2.6, 0xd6a63a, 1.4)
        s.put('ji-qin-0', -8.2, .4, -80); s.tree('huai', 15, 14, 11)
        view(s, (-6.6, -18.6, 8), (0, 2, 1.9), 43, .25)


# ---------------------------------------------------------------- 城外的資源地：大地圖上的那幾個模型，拉近看

@scene('grain', 1, 2)
@scene('iron', 1, 2)
@scene('salt', 1, 2)
@scene('well', 1, 2)
@scene('horse', 1, 2)
@scene('wood', 1, 2)
def site(s, n):
    kind = s.name[:-1]
    sea = kind == 'salt'
    s.ground(soil(s, [('o', (0, 0, 27, 24))] if kind in ('iron', 'salt', 'well') else [], {'salt': 0xb7a98a, 'iron': 0x93714e}.get(kind, 0xa98a5a)), rough=.10)
    s.put(f'realm-{kind}{n}', 0, 0)
    r = random.Random(s.seed)
    trees = {'wood': ('song', 'song', 'huai'), 'iron': ('song',), 'salt': (), 'well': ('zhu', 'huai')}.get(kind, ('huai', 'yang'))
    for i in range(9 if trees else 0):
        a = math.pi * (.04 + .92 * i / 8) + r.uniform(-.1, .1)
        s.tree(trees[i % len(trees)], 39 * math.cos(a) + r.uniform(-3, 3), 33 * math.sin(a) + r.uniform(-2, 6), r.uniform(8, 12))
    view(s, (-14, -50, 31), (0, -1.5, 3), 46 if n > 1 else 50, .17)


@scene('empty', 0)
def empty(s, n):
    """空地：整平了，拉線打樁，旁邊堆著木料。"""
    s.ground(soil(s, [('b', (0, 0, 15, 11))], 0xb39260))
    pegs = [(-5, -3.4), (4.6, -3.4), (4.6, 3.4), (-5, 3.4)]
    posts(s, pegs, .9, .08)
    rope = s.plain('rope', 0xd9c48c)
    for a, b in zip(pegs, pegs[1:] + pegs[:1]):
        s.rod((*a, .7), (*b, .7), .03, rope, 5)
    logs(s, 5.6, 6.2, 3, 8, 4.2, .24); logs(s, -6.6, 6, 2, -10, 3.4, .22)
    s.tree('huai', -11, 12, 8); s.tree('yang', 11, 14, 9)
    grass(s, 380, (-13, 13, -10, 12), .45, lambda x, y: abs(x) > 7.8 or abs(y) > 5.6)
    view(s, (-4.6, -14.6, 7.6), (0, 1, .7), 42, .27)
