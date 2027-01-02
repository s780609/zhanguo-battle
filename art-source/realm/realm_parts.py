"""大地圖第一批模型：都城和一般城的城牆（0–3 級）、城裡、城外的屋舍、關城。

都照地面是平的做，原點在地面中心，+z 朝北。遊戲會讓每個頂點跟著地面高低走，所以長的牆要切成一段一段。
城牆和城裡分成兩個檔，遊戲疊起來用；城裡照最厚的牆留空，四級都放得下。
far = True 是遠看用的，面數大約四分之一：一排屋子併成一長條，不做雉堞和屋脊。
"""
import math
import random

import numpy as np

from realm_core import DEEP, FOOT, Mesh, ROW, hall, ridge, roof, spin, unit, v3

OUT = {'capital': 5.28, 'city': 3.62}       # 城牆外面的腳，從中心量。馬面和角樓再往外 .2
LEVELS = [(.75, .36), (1.0, .42), (1.3, .47), (1.6, .52)]       # 每一級：牆高、牆頂多厚
LEAN = .16                                  # 牆每高 1 往裡收多少
GATE = .27                                  # 城門洞的半寬
PIER = .78                                  # 城門墩臺的半寬
FLOOR = .03                                 # 街道的土面比地面高一點
GREY, WARM = np.array((1.0, .95, .88)), np.array((1.0, .95, .88))


def cuts(a, b, most):
    n = max(1, math.ceil((b - a) / most - 1e-6))
    return [a + (b - a) * i / n for i in range(n + 1)]


def grid(m, pts, row, tint=1.0, flip=False, **k):
    """一條帶子：pts 是好幾排點，排和排之間做四邊形。"""
    for a, b in zip(pts, pts[1:]):
        for i in range(len(a) - 1):
            q = [a[i], a[i + 1], b[i + 1], b[i]]
            m.face(q[::-1] if flip else q, row, tint, **k)


def batter(m, x0, x1, z0, z1, y0, y1, lean, row='EARTH', top='PAVE', tint=1.0, skip='', deep=None, most=9.0):
    """往上收的夯土臺。x0…z1 是 y0 那一圈；deep 是往地下伸到哪裡。回傳頂上那一圈。"""
    d = (y1 - y0) * lean
    X0, X1, Z0, Z1 = x0 + d, x1 - d, z0 + d, z1 - d
    for name, (ax, az, AX, AZ), (bx, bz, BX, BZ) in (('z', (x1, z0, X1, Z0), (x0, z0, X0, Z0)), ('Z', (x0, z1, X0, Z1), (x1, z1, X1, Z1)), ('x', (x0, z0, X0, Z0), (x0, z1, X0, Z1)), ('X', (x1, z1, X1, Z1), (x1, z0, X1, Z0))):
        if name in skip:
            continue
        t = cuts(0, 1, most / max(abs(ax - bx) + abs(az - bz), 1e-6))
        row_at = lambda p, q, P, Q, y: [v3(p + (q - p) * k, y, P + (Q - P) * k) for k in t]
        low, high = row_at(ax, bx, az, bz, y0), row_at(AX, BX, AZ, BZ, y1)
        for i in range(len(t) - 1):
            m.face([low[i], low[i + 1], high[i + 1], high[i]], row, tint, base=y0 if deep is None else 0)
            if deep is not None:
                m.face([v3(low[i][0], deep, low[i][2]), v3(low[i + 1][0], deep, low[i + 1][2]), low[i + 1], low[i]], row, tint, v=(0, 0, .03, .03))
    if top:
        for a, b in zip(cuts(X0, X1, .9), cuts(X0, X1, .9)[1:]):
            m.face([v3(a, y1, Z1), v3(b, y1, Z1), v3(b, y1, Z0), v3(a, y1, Z0)], top, tint)
    return X0, X1, Z0, Z1


def merlons(m, a, b, y, rng, thick=.07, high=.12, step=.34, tint=1.0, out=-1, low=.07):
    """一道女牆：矮牆上一個一個的雉堞。a、b 是外緣的兩端（x, z），和座標軸平行，out 是牆在線的哪一側。"""
    (ax, az), (bx, bz) = a, b
    along = ax != bx
    lo, hi = (min(ax, bx), max(ax, bx)) if along else (min(az, bz), max(az, bz))
    fix = az if along else ax
    f0, f1 = sorted((fix, fix + out * thick))
    for s, e in zip(cuts(lo, hi, 1.1), cuts(lo, hi, 1.1)[1:]):
        m.box((s, y, f0) if along else (f0, y, s), (e, y + low, f1) if along else (f1, y + low, e), 'EARTH', tint, top='PAVE', skip='yxX' if along else 'yzZ', v=(.4, .47))
    n = max(1, round((hi - lo) / step))
    w = (hi - lo) / n
    for i in range(n):
        s, e, k = lo + w * (i + .16), lo + w * (i + .84), tint * rng.uniform(.93, 1.0)
        m.box((s, y + low, f0) if along else (f0, y + low, s), (e, y + high, f1) if along else (f1, y + high, e), 'EARTH', k, top='PAVE', v=(.5, .55))


def flag(m, x, z, y, far, high=.62, big=1.0, turn=0.0):
    """一面旗：木竿、竿頂、飄起來的布（國色）。"""
    r = .011 * big
    top = y + high * big
    if not far:
        for i in range(3):
            a, b = math.tau * i / 3, math.tau * (i + 1) / 3
            m.face([v3(x + r * math.cos(b), y - .05, z + r * math.sin(b)), v3(x + r * math.cos(a), y - .05, z + r * math.sin(a)), v3(x + r * math.cos(a) * .7, top, z + r * math.sin(a) * .7), v3(x + r * math.cos(b) * .7, top, z + r * math.sin(b) * .7)], 'WOOD', .8, v=(.2, .2, .6, .6))
    n, w, h = (1 if far else 4), .34 * big, .24 * big
    at = lambda t, e: v3(x + t * w * math.cos(turn), top - .03 * big - e * h - .05 * big * t * t + e * .03 * big * t, z - t * w * math.sin(turn)) + v3(math.sin(turn), 0, math.cos(turn)) * .035 * big * math.sin(t * 5.2) * (t > 0)
    side = lambda t: unit(v3(math.sin(turn), 0, math.cos(turn)) - v3(math.cos(turn), 0, -math.sin(turn)) * .035 * 5.2 / .34 * math.cos(t * 5.2) * (0 if far else 1))
    for i in range(n):
        s, t = i / n, (i + 1) / n
        for sign in (1, -1):
            q, k, v, o = [at(s, 1), at(t, 1), at(t, 0), at(s, 0)], [s, t, t, s], [0, 0, 1, 1], [side(s), side(t), side(t), side(s)]
            if sign < 0:
                q, v, o = q[::-1], v[::-1], [-a for a in o[::-1]]
            m.face(q, 'CLOTH', 1.0, v=v, normals=o, u=s * w, dyed=True)


def tower(m, cx, cz, y, w, l, far, storeys=1, tall=.24, high=.24, over=.13, tint=GREY, stage=True):
    """城樓、角樓：木造，四坡瓦頂。storeys = 2 時上面再收一層。"""
    if stage:
        m.box((cx - w / 2 - .05, y, cz - l / 2 - .05), (cx + w / 2 + .05, y + .05, cz + l / 2 + .05), 'WOOD', .9, top='PAVE')
        y += .05
    for i in range(storeys):
        last = i == storeys - 1
        short = min(w, l) / 2 + over
        if last:
            hall(m, cx, cz, w, l, y, tall, high, over=over, hip=min(short, max(w, l) / 2 + over - .02), axis='x' if w >= l else 'z', rtint=tint, ridges=0 if far else 2, u=0)
        else:
            skirt(m, cx, cz, w / 2 - .10, l / 2 - .10, y, tall, .10, .10, over, far, tint)
            y += tall + .07
            w, l = w - .22, l - .22
    return y + tall + high


def skirt(m, cx, cz, ix, iz, y, tall, depth, rise, over, far, tint=GREY):
    """繞著一座臺的廊屋：外面一圈牆，屋頂從臺邊往外斜下來。ix、iz 是臺的半寬。"""
    ox, oz, ex, ez, top = ix + depth, iz + depth, ix + depth + over, iz + depth + over, y + tall
    e = top - rise * over / depth * .55
    for t, a, b, A, B in ((0, ox, oz, ix, iz), (1, oz, ox, iz, ix), (2, ox, oz, ix, iz), (3, oz, ox, iz, ix)):
        S = lambda x, h, z: spin(v3(x, h, z), t * math.pi / 2) + v3(cx, 0, cz)
        ea, eb = a + over, b + over
        m.face([S(a, y, -b), S(-a, y, -b), S(-a, top, -b), S(a, top, -b)], 'HALL', 1.0, v=(0, 0, 1, 1), u=0)
        slope = math.hypot(top + rise - e, eb - B) / ROW['TILE'][2]
        m.face([S(ea, e, -eb), S(-ea, e, -eb), S(-A, top + rise, -B), S(A, top + rise, -B)], 'TILE', tint, v=(0, 0, min(1, slope), min(1, slope)))
        if not far:
            m.face([S(ea, e - .03, -eb), S(-ea, e - .03, -eb), S(-ea, e, -eb), S(ea, e, -eb)], 'EAVE', tint, v=(.1, .1, .9, .9))
            m.face([S(-ea, e - .03, -eb), S(ea, e - .03, -eb), S(a, top - .01, -b), S(-a, top - .01, -b)], 'WOOD', .7, v=(.3, .3, .7, .7))
            ridge(m, S(ea, e, -eb), S(A, top + rise, -B), .016, tint, ends=False)


# ---------------------------------------------------------------- 城牆

def wall(kind, level, far=False):
    """一圈城牆，四面城門、四座角樓。等級高的又高又厚，2 級起城樓兩層，3 級加馬面。"""
    m, rng = Mesh(), random.Random(level * 10 + (kind == 'city'))
    R, (h, t) = OUT[kind], LEVELS[level]
    lean = h * LEAN
    warm = WARM
    for s in range(4):
        m.turn, m.shift = s * math.pi / 2, s * 1.7                     # 先做南面（-z 朝外），再轉
        outer = lambda y: -R + y * LEAN
        inner = -R + lean + t + lean * .6
        for k in (-1, 1):
            a, b = sorted((k * (PIER - .06), k * (R - lean - .3)))
            xs = cuts(a, b, 2.2 if far else 1.0)
            line = lambda y, z: [v3(x, y, z) for x in xs]
            grid(m, [line(0, outer(0))[::-1], line(h, outer(h))[::-1]], 'EARTH', warm)
            grid(m, [line(DEEP, outer(0))[::-1], line(0, outer(0))[::-1]], 'EARTH', warm, v=(0, 0, .03, .03))
            grid(m, [line(0, inner), line(h, -R + lean + t)], 'EARTH', warm * .97)
            grid(m, [line(DEEP, inner), line(0, inner)], 'EARTH', warm, v=(0, 0, .03, .03))
            grid(m, [line(h, -R + lean + t), line(h, outer(h))], 'PAVE', warm * (.86 if far else 1))
            if not far:
                merlons(m, (a + (.05 if k < 0 else 0), -R + lean), (b - (.05 if k > 0 else 0), -R + lean), h, rng, out=1, tint=.98)
                m.box((a, h, -R + lean + t - .05), (b, h + .05, -R + lean + t), 'EARTH', .97, top='PAVE', skip='yxX', v=(.4, .45))
            if level == 3:                                             # 馬面
                for c in ((R + PIER) / 2,) if kind == 'city' else (R * .41, R * .70):
                    w, z = .34, -R - .2
                    X0, X1, Z0, Z1 = batter(m, k * c - w, k * c + w, z, -R + lean + .1, 0, h, LEAN, tint=warm, skip='Z', deep=DEEP)
                    if not far:
                        merlons(m, (X0, Z0), (X1, Z0), h, rng, out=1, tint=.98)
                        for x, o in ((X0, 1), (X1, -1)):
                            merlons(m, (x, Z0 + .07), (x, -R + lean), h, rng, out=o, step=.2, tint=.98)
        gate(m, R, h, t, level, far, rng)
        corner(m, R, h, t, level, far, rng)
    m.turn = m.shift = 0
    return m


def gate(m, R, h, t, level, far, rng):
    """城門：往外凸一點的墩臺，中間門洞走得過去，上面城樓。"""
    lean, H = h * LEAN, h + .08
    z0, z1 = -R - .14, -R + lean + t + lean * .6 + .10
    Z0, Z1, W = z0 + H * LEAN, z1 - H * LEAN * .6, PIER - H * LEAN * .6
    up = min(.74, h * .66)                                              # 門洞多高
    for side in (0, 1):                                 # 外面、裡面：門洞左右和上面
        z = (lambda y: z0 + y * LEAN) if side == 0 else (lambda y: z1 - y * LEAN * .6)
        px = lambda y: PIER - y * LEAN * .6
        for k in (-1, 1):
            q = [v3(k * GATE, 0, z(0)), v3(k * px(0), 0, z(0)), v3(k * px(up), up, z(up)), v3(k * GATE, up, z(up))]
            b = [v3(k * GATE, DEEP, z(0)), v3(k * px(0), DEEP, z(0)), q[1], q[0]]
            right = (k > 0) == (side == 1)
            m.face(q if right else q[::-1], 'EARTH', .97)
            m.face(b if right else b[::-1], 'EARTH', .97, v=(0, 0, .03, .03) if right else (.03, .03, 0, 0))
        q = [v3(-px(up), up, z(up)), v3(px(up), up, z(up)), v3(W, H, z(H)), v3(-W, H, z(H))]
        m.face(q if side else q[::-1], 'EARTH', .97)
        y0, y1, d = up - .05, up + .03, .03 if side else -.03            # 門楣
        m.box((-GATE - .1, y0, min(z(up) - .02, z(up) + d)), (GATE + .1, y1, max(z(up) + .02, z(up) + d)), 'WOOD', .95, skip='' if not far else 'yxX')
    for k in (-1, 1):                                                   # 墩臺兩側、門洞裡面
        q = [v3(k * PIER, 0, z1), v3(k * PIER, 0, z0), v3(k * W, H, Z0), v3(k * W, H, Z1)]
        m.face(q if k > 0 else q[::-1], 'EARTH', .96)
        m.face(([v3(k * PIER, DEEP, z1), v3(k * PIER, DEEP, z0), q[1], q[0]])[::1 if k > 0 else -1], 'EARTH', .96, v=(0, 0, .03, .03)[::1 if k > 0 else -1])
        q = [v3(k * GATE, DEEP, z0), v3(k * GATE, DEEP, z1), v3(k * GATE, up, z1 - up * LEAN * .6), v3(k * GATE, up, z0 + up * LEAN)]
        m.face(q if k > 0 else q[::-1], 'WOOD', .62, v=[.05, .05, .95, .95])
        if not far:                                                     # 門扇，往裡開
            hinge, tip = v3(k * (GATE - .01), 0, z0 + .3), v3(k * (GATE - .10), 0, z0 + .3 + GATE * .92)
            for a, b in ((hinge, tip), (tip, hinge)):
                m.face([a, b, b + v3(0, up - .06, 0), a + v3(0, up - .06, 0)], 'DOOR', .95, v=(0, 0, 1, 1), u=0)
    m.face([v3(-GATE, up, z0 + up * LEAN), v3(GATE, up, z0 + up * LEAN), v3(GATE, up, z1 - up * LEAN * .6), v3(-GATE, up, z1 - up * LEAN * .6)], 'WOOD', .5)
    m.face([v3(-W, H, Z1), v3(W, H, Z1), v3(W, H, Z0), v3(-W, H, Z0)], 'PAVE', .97)
    if not far:
        merlons(m, (-W, Z0), (W, Z0), H, rng, out=1, tint=.97)
        for x, o in ((-W, 1), (W, -1)):
            merlons(m, (x, Z0 + .07), (x, Z1), H, rng, out=o, step=.3, tint=.97)
    deep = Z1 - Z0
    w, l = 2 * W - .34, max(.34, min(.62, deep - .26))
    tower(m, 0, (Z0 + Z1) / 2 + .02, H, w, l, far, 2 if level >= 2 else 1, tall=.22 if level >= 2 else .25, high=.24 if level else .20)
    for k in (-1, 1) if not far else (1,):
        flag(m, k * (W - .05), Z0 + .05, H + .1, far, turn=.5 + k * .1)


def corner(m, R, h, t, level, far, rng):
    """角樓：四角往外凸的墩臺，上面一座方樓。"""
    H, w = h + .06, t + h * LEAN * 1.6 + .34
    x0, z0 = -R - .17, -R - .17
    X0, X1, Z0, Z1 = batter(m, x0, x0 + w, z0, z0 + w, 0, H, LEAN * .8, tint=.97, deep=DEEP)
    if not far:
        merlons(m, (X0, Z0), (X1, Z0), H, rng, out=1, step=.3, tint=.97)
        merlons(m, (X0, Z0 + .07), (X0, Z1), H, rng, out=1, step=.3, tint=.97)
    d = min(.56, X1 - X0 - .24)
    tower(m, (X0 + X1) / 2 + .03, (Z0 + Z1) / 2 + .03, H, d, d, far, 2 if level == 3 else 1, tall=.20, high=.22 if level else .18, over=.11)
    if level and not far:
        flag(m, X1 - .06, Z0 + .1, H + .02, far, high=.52, turn=.55)


# ---------------------------------------------------------------- 屋子

SLATE = [GREY * k for k in (.86, .94, 1.0, 1.06)]
STRAW = [np.array(c) for c in ((1.0, .97, .92), (.90, .88, .86), (.80, .80, .80), (1.0, .93, .80))]


def own(x, z):
    return random.Random(round(x * 50) * 7919 + round(z * 50))


def home(m, x, z, w, l, far, thatch=False, turn=0.0, tall=None):
    """一間民居：抹泥的牆、木柱、兩坡頂。顏色和高矮由位置決定，遠近兩級才會一樣，也不會用掉排房子的亂數。"""
    rng = own(x, z)
    tall = tall or rng.uniform(.165, .215)
    kind, tint = ('THATCH', rng.choice(STRAW)) if thatch else ('TILE', rng.choice(SLATE))
    high = l * (.50 if thatch else .40)
    k = rng.uniform(.86, 1.0)
    wall_tint = np.array((1, .985, .96)) * k
    over, at = .055 if not thatch else .07, (x, z)
    S = lambda *p: spin(v3(*p), turn, at)
    x0, x1, z0, z1 = x - w / 2, x + w / 2, z - l / 2, z + l / 2
    u = rng.random() * 2.2
    for (ax, az), (bx, bz), gable in (((x1, z0), (x0, z0), 0), ((x0, z1), (x1, z1), 0), ((x1, z1), (x1, z0), 1), ((x0, z0), (x0, z1), 1)):
        if gable:
            m.face([S(ax, FOOT, az), S(bx, FOOT, bz), S(bx, tall, bz), S((ax + bx) / 2, tall + high * .97, (az + bz) / 2), S(ax, tall, az)], 'PLASTER', wall_tint * .97, v=(0, 0, .8, 1, .8))
        else:
            m.face([S(ax, FOOT, az), S(bx, FOOT, bz), S(bx, tall, bz), S(ax, tall, az)], 'MUDWALL', wall_tint, v=(0, 0, 1, 1), u=u)
    drop = high / (l / 2) * over
    e, peak = tall - drop, tall + high + .012
    R0, R1 = S(x0 - over, peak, z), S(x1 + over, peak, z)
    a, b, c, d = S(x0 - over, e, z0 - over), S(x1 + over, e, z0 - over), S(x1 + over, e, z1 + over), S(x0 - over, e, z1 + over)
    k = min(1, math.hypot(high + drop, l / 2 + over) / ROW[kind][2])
    off = rng.random() * 3
    th = v3(0, -.022 if not thatch else -.035, 0)
    for p, q, s, t in ((b, a, R0, R1), (d, c, R1, R0)):
        m.face([p, q, s, t], kind, tint, v=(0, 0, k, k), u=off)
        if not far:
            m.face([p + th, q + th, q, p], 'EAVE' if kind == 'TILE' else 'THATCH', tint, v=(.1, .1, .9, .9) if kind == 'TILE' else (.0, .0, .12, .12), u=off)
    if not far:
        ridge(m, R0, R1, .017 if kind == 'TILE' else .022, tint if kind == 'TILE' else tint * np.array((.95, .80, .56)), ends=False)


def rows_of(m, x0, x1, z0, z1, rng, far, thatch, pitch=.43, size=(.30, .50), gap=.05, skip=.04):
    """一個里：一排一排坐北朝南的屋子，偶爾一間轉過來當廂房。遠看一排併成一長條。"""
    n = max(1, round((z1 - z0) / pitch))
    step = (z1 - z0) / n
    for j in range(n):
        z, x, run = z0 + step * (j + .5), x0, []
        while x1 - x > size[0] * .8:
            w = min(rng.uniform(*size), x1 - x)
            if x1 - x - w < size[0] * .6:
                w = x1 - x
            l, roll = rng.uniform(.25, .30), rng.random()
            old, lift = rng.random() < thatch, rng.uniform(-.03, .03)
            if roll > skip:
                run.append((x, w, old))
                if not far:
                    if roll > .88 and w < .5:
                        home(m, x + w / 2, z + lift, min(.40, step - .04), min(.27, w - .09), far, old, math.pi / 2)
                    else:
                        home(m, x + w / 2, z + lift, w - gap, l, far, old)
            elif far and run:
                lump(m, run, z, gap)
                run = []
            x += w
        if far and run:
            lump(m, run, z, gap)


def lump(m, run, z, gap):
    """遠看：同樣屋頂的併在一起，一段最多三間。"""
    while run:
        n = 1
        while n < min(3, len(run)) and run[n][2] == run[0][2]:
            n += 1
        a, b = run[0][0], run[n - 1][0] + run[n - 1][1]
        home(m, (a + b) / 2, z, b - a - gap, .30, True, run[0][2], tall=.19)
        run = run[n:]


def fence(m, x0, x1, z0, z1, high, far, tint=.97, gaps=(), thick=.06, cap=True):
    """一圈矮土牆，頂上蓋瓦。gaps 是哪幾面中間留門（s n w e）。"""
    for name, a, b in (('s', (x0, z0), (x1, z0)), ('n', (x0, z1), (x1, z1)), ('w', (x0, z0), (x0, z1)), ('e', (x1, z0), (x1, z1))):
        along = name in 'sn'
        lo, hi, fix = (a[0], b[0], a[1]) if along else (a[1], b[1], a[0])
        mid, g = (lo + hi) / 2, .17
        for s, e in ((lo, mid - g), (mid + g, hi)) if name in gaps else ((lo, hi),):
            for p, q in zip(cuts(s, e, 1.2), cuts(s, e, 1.2)[1:]):
                box = ((p, FOOT, fix - thick / 2), (q, high, fix + thick / 2)) if along else ((fix - thick / 2, FOOT, p), (fix + thick / 2, high, q))
                ends = '' if name in gaps else ('xX' if along else 'zZ')
                m.box(*box, 'PLASTER', tint, skip='y' + ('Y' if cap and not far else '') + ends, v=(0, .6), top='RIDGE')
                if cap and not far:
                    roof(m, *((p, q, fix - thick, fix + thick) if along else (fix - thick, fix + thick, p, q)), high, .045, 0, 'TILE', GREY, 'x' if along else 'z', .0, 0)


def granary(m, x, z, r, far):
    """圓倉：土牆、錐形草頂。"""
    n, h, peak = (5 if far else 9), .26, .46
    tint = own(x, z).choice(STRAW)
    p = [(math.cos(math.tau * i / n), math.sin(math.tau * i / n)) for i in range(n + 1)]
    for i in range(n):
        (a, b), (c, d) = p[i], p[i + 1]
        m.face([v3(x + c * r, FOOT, z + d * r), v3(x + a * r, FOOT, z + b * r), v3(x + a * r, h, z + b * r), v3(x + c * r, h, z + d * r)], 'PLASTER', .95, v=(0, 0, 1, 1), normals=[v3(c, 0, d), v3(a, 0, b), v3(a, 0, b), v3(c, 0, d)], u=i * .1)
        o = r * 1.28
        up = lambda s, t: v3(s, 1.1, t)
        m.face([v3(x + c * o, h - .05, z + d * o), v3(x + a * o, h - .05, z + b * o), v3(x, peak, z)], 'THATCH', tint, v=(0, 0, .6), normals=[up(c, d), up(a, b), up((a + c) / 2, (b + d) / 2)], u=i * .12)


def floor(m, r, far, gate_to):
    """城裡的土面：一格一格，跟得上地面的起伏。"""
    y = FLOOR if not far else FLOOR + .03
    xs = cuts(-r, r, .9 if not far else 1.7)
    for i, (a, b) in enumerate(zip(xs, xs[1:])):
        for j, (c, d) in enumerate(zip(xs, xs[1:])):
            m.shift = (j * 7 % 5) * 1.3
            k = .90 + .06 * math.sin(i * 2.3 + j * 1.7)
            m.face([v3(a, y, d), v3(b, y, d), v3(b, y, c), v3(a, y, c)], 'PAVE', k, v=(0, 0, 1, 1) if j % 2 else (1, 1, 0, 0), kind=4)
    m.shift = 0
    for s in range(4):                                                 # 穿過城門的路
        m.turn = s * math.pi / 2
        m.face([v3(-GATE, y, -r), v3(GATE, y, -r), v3(GATE, y, -gate_to), v3(-GATE, y, -gate_to)], 'PAVE', .9, v=(0, 0, 1, 1), kind=4)
    m.turn = 0


def room(kind):
    """城裡可以蓋屋子的半寬：最厚的城牆再空一條街。"""
    h, t = LEVELS[3]
    return OUT[kind] - (h * LEAN * 1.6 + t) - .17


def town(kind, look=0, far=False):
    """城裡：街道、一個一個里、官署或宮殿。"""
    m, rng = Mesh(), random.Random(77 + look * 13 + (kind == 'capital') * 5)
    r, street = room(kind), .26
    floor(m, OUT[kind] - .30, far, gate_to=OUT[kind] + .12)
    heart = 2.12 if kind == 'capital' else .92
    lanes = {'capital': [.0, 2.12, r], 'city': [[.0, 1.30, r], [.0, .92, 1.75, r], [.0, 1.55, r]][look]}[kind]
    if kind == 'capital':
        lanes = [.0, 1.10, 2.12, 3.02, r]
    lanes_z = lanes if kind == 'capital' or look != 2 else [.0, .92, r]
    for sx in (-1, 1):
        for sz in (-1, 1):
            for i, (a, b) in enumerate(zip(lanes, lanes[1:])):
                for j, (c, d) in enumerate(zip(lanes_z, lanes_z[1:])):
                    a0, b0 = a + (street if i == 0 else .055), b - (.055 if i < len(lanes) - 2 else 0)
                    c0, d0 = c + (street if j == 0 else .055), d - (.055 if j < len(lanes_z) - 2 else 0)
                    if a < heart - .01 and c < heart - .01:             # 中間留給宮殿、官署
                        if b <= heart + .01 and d <= heart + .01:
                            continue
                        if b > d:
                            a0 = heart + .12
                        elif d > b:
                            c0 = heart + .12
                        else:
                            a0 = heart + .12
                        if b0 - a0 < .3 or d0 - c0 < .25:
                            continue
                    x0, x1 = sorted((sx * a0, sx * b0))
                    z0, z1 = sorted((sz * c0, sz * d0))
                    off = max(a, c) / r
                    special = (i, j, sx, sz)
                    if special == (len(lanes) - 2, 0, 1, -1):            # 市：空場，兩排棚子
                        fence(m, x0, x1, z0, z1, .12, far, gaps='sn')
                        for z in cuts(z0 + .2, z1 - .2, .55):
                            home(m, (x0 + x1) / 2, z, x1 - x0 - .35, .20, far, True, tall=.14)
                        continue
                    if special == (len(lanes) - 2, len(lanes_z) - 2, -1, 1) :      # 倉：圓倉幾座
                        fence(m, x0, x1, z0, z1, .12, far, gaps='s')
                        for x in cuts(x0 + .24, x1 - .24, .50):
                            for z in cuts(z0 + .24, z1 - .24, .50):
                                granary(m, x, z, .15, far)
                        continue
                    walled, way = rng.random() < .8, rng.random() < .5
                    if not far and x1 - x0 > .8 and walled:
                        fence(m, x0, x1, z0, z1, .10, far, gaps='sn' if way else 'we', cap=False, thick=.035)
                    rows_of(m, x0 + .04, x1 - .04, z0 + .01, z1 - .01, rng, far, (.15 if kind == 'capital' else .32) + .28 * off)
    (palace if kind == 'capital' else office)(m, far, rng, look)
    return m


def stairs(m, x, w, z0, y0, z1, y1, far, tint=.97):
    """一道往北上去的臺階。"""
    n = 1 if far else max(3, round((y1 - y0) / .05))
    for i in range(n):
        za, zb = z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + 1) / n
        ya, yb = y0 + (y1 - y0) * i / n, y0 + (y1 - y0) * (i + 1) / n
        if far:
            m.face([v3(x + w, ya, za), v3(x - w, ya, za), v3(x - w, yb, zb), v3(x + w, yb, zb)], 'PAVE', tint, v=(0, 0, 1, 1))
        else:
            m.face([v3(x + w, ya, za), v3(x - w, ya, za), v3(x - w, yb, za), v3(x + w, yb, za)], 'PAVE', tint * .92, v=(.4, .4, .45, .45))
            m.face([v3(x - w, yb, zb), v3(x + w, yb, zb), v3(x + w, yb, za), v3(x - w, yb, za)], 'PAVE', tint, v=(.5, .5, .6, .6))
    for k in (-1, 1):                                                   # 兩邊的垂帶
        a, b = x + k * w, x + k * (w + .05)
        lo, hi = min(a, b), max(a, b)
        m.face([v3(hi, y0 + .03, z0), v3(lo, y0 + .03, z0), v3(lo, y1 + .03, z1), v3(hi, y1 + .03, z1)], 'PAVE', 1.0, v=(.1, .1, .3, .3))
        for e in (lo, hi):
            q = [v3(e, min(y0, 0) + FOOT, z1), v3(e, min(y0, 0) + FOOT, z0), v3(e, y0 + .03, z0), v3(e, y1 + .03, z1)]
            m.face(q if e == hi else q[::-1], 'EARTH', .97, v=(.1, .1, .2, .5) if e == hi else (.5, .2, .1, .1))


def palace(m, far, rng, look=0):
    """高臺宮殿：三層夯土臺，每層繞一圈廊屋，最上面兩重簷的大殿。外面一圈宮牆，南面雙闕。"""
    q = 2.0
    fence(m, -q, q, -q, q, .24, far, gaps='snwe', thick=.09)
    for s in range(4):
        m.turn = s * math.pi / 2
        for k in (-1, 1):                                               # 宮門兩邊
            m.box((k * .30 - .13, FOOT, -q - .13), (k * .30 + .13, .40 if s else .74, -q + .13), 'EARTH', .98, top='PAVE')
            tower(m, k * .30, -q, .40 if s else .74, .22, .22, far, 1, tall=.12, high=.12, over=.07, stage=False)
    m.turn = 0
    for k in (-1, 1):                                                   # 南面東西兩座偏殿
        for z in (-1.66, 1.66):
            hall(m, k * 1.18, z, .86, .26, FLOOR, .19, .14, over=.06, hip=.14, rtint=GREY, ridges=0 if far else 2, foot=FLOOR, u=.4)
        hall(m, k * 1.70, .0 + (.72 if k > 0 else -.72), .24, .74, FLOOR, .18, .13, over=.06, hip=.14, axis='z', rtint=GREY, ridges=0 if far else 2, foot=FLOOR, u=.4)
    tiers = [(1.44, 1.32, 0, .55), (.98, .88, .55, 1.08), (.58, .50, 1.08, 1.58)]
    for i, (hx, hz, y0, y1) in enumerate(tiers):
        batter(m, -hx, hx, -hz, hz, y0, y1, .10, tint=1.0, deep=DEEP if i == 0 else None)
        if i:
            skirt(m, 0, 0, hx - .03, hz - .03, y0, .19, .15, .10, .07, far)
        d = (y1 - y0) * .10
        if not far:                                                     # 臺邊的木欄
            for s, (a, b) in enumerate(((hx - d, hz - d), (hz - d, hx - d)) * 2):
                m.turn = s * math.pi / 2
                for lo, hi in ((-a, -.34), (.34, a)) if s == 0 else ((-a, a),):
                    m.box((lo, y1, -b), (hi, y1 + .055, -b + .025), 'WOOD', (1.0, .72, .58), skip='yxX')
            m.turn = 0
    stairs(m, 0, .30, -1.84, FLOOR, -1.27, .55, far)
    stairs(m, 0, .22, -1.22, .55, -.83, 1.08, far)
    stairs(m, 0, .16, -.80, 1.08, -.45, 1.58, far)
    for k in (-1, 1):                                                   # 臺角四座亭
        for z in (-1, 1):
            tower(m, k * 1.24, z * 1.14, .55, .22, .22, far, 1, tall=.16, high=.15, over=.07, stage=False)
    y = 1.58
    m.box((-.52, y, -.43), (.52, y + .05, .43), 'PAVE', 1.0, top='PAVE')
    y += .05
    skirt(m, 0, 0, .40, .28, y, .24, .12, .11, .11, far)
    roof_y = y + .24 + .09
    hall(m, 0, 0, .78, .54, roof_y, .20, .30, over=.15, hip=.34, rtint=GREY, ridges=0 if far else 2, u=0)
    for k in (-1, 1):
        flag(m, k * 1.32, -1.2, .55, far, high=.9, big=1.15, turn=.5)
        flag(m, k * .72, -q - .12, 0, far, high=.95, big=1.1, turn=.45)


def office(m, far, rng, look=0):
    """官署：圍牆、前門、正堂、兩廂，後面一座望樓。"""
    q = .80
    fence(m, -q, q, -q, q, .17, far, gaps='s', thick=.07)
    m.box((-.52, FOOT, .02), (.52, .13, .62), 'EARTH', 1.0, top='PAVE')
    hall(m, 0, .33, .86, .40, .13, .24, .24, over=.10, hip=.22, rtint=GREY, ridges=0 if far else 2, u=0)
    stairs(m, 0, .13, -.14, FLOOR, .02, .13, far)
    for k in (-1, 1):
        hall(m, k * .60, -.30, .22, .52, FLOOR, .18, .12, over=.055, hip=.12, axis='z', rtint=GREY, ridges=0 if far else 2, u=.4)
        m.box((k * .24 - .07, FOOT, -q - .07), (k * .24 + .07, .30, -q + .07), 'PLASTER', .97)
        flag(m, k * .40, -q - .10, 0, far, high=.72, turn=.5)
    hall(m, 0, -q, .62, .20, .26, .10, .13, over=.07, hip=.15, rtint=GREY, ridges=0 if far else 2, u=.3)
    x = (.56, -.56, .56)[look]
    batter(m, x - .17, x + .17, .48, .76, FOOT, .46, .06, tint=.98)
    tower(m, x, .62, .46, .24, .20, far, 1, tall=.16, high=.14, over=.07, stage=False)


def suburb(kind, size, far=False):
    """城外的屋舍，離牆 .9 到 3.2。1 是四座城門外的街，2 再繞成一圈。每一戶是可以單獨拿掉的一塊（水裡不蓋）。"""
    m, rng = Mesh(), random.Random(131 + size + (kind == 'city') * 7)
    R, spots = OUT[kind], []
    def add(x, z, w, l, turn, old):
        gap = .5 * (w + l) * .72
        if all((x - a) ** 2 + (z - b) ** 2 > (gap + c) ** 2 * .74 for a, b, c in spots):
            spots.append((x, z, gap))
            m.part(x, z)
            yard = rng.random()
            clear = lambda p: min(abs(p[0]), abs(p[1]))                 # 小屋和草垛放在離路遠的那一邊
            home(m, x, z, w, l, far, old, turn)
            if yard < .32 and not far:                                 # 旁邊一間小的
                c, s, d = math.cos(turn), math.sin(turn), w / 2 + .15
                home(m, *max((x + c * d, z - s * d), (x - c * d, z + s * d), key=clear), .24, .20, far, True, turn + math.pi / 2, tall=.13)
            elif yard > .80 and not far:                               # 草垛
                granary(m, *max((x + .05, z + l / 2 + .20), (x + .05, z - l / 2 - .20), key=clear), .09, far)
    for s in range(4):
        a = s * math.pi / 2
        out, side = spin(v3(0, 0, -1), a), spin(v3(1, 0, 0), a)
        n, last = 0, 3.1 if size == 2 else 2.7
        for k in (-1, 1):                                              # 沿著路的兩排
            d = .95
            while d < last:
                w, l = rng.uniform(.32, .48), rng.uniform(.25, .30)
                for depth, chance in ((.66, 1.05 - .12 * d), (1.12, .95 - .22 * d), (1.62, .62 - .16 * d)):
                    if rng.random() < chance:
                        p = out * (R + d + w / 2) + side * k * (depth + rng.uniform(-.05, .05))
                        face = a + math.pi / 2 * (rng.random() < .72) + rng.uniform(-.09, .09)
                        add(p[0], p[2], w, l, face, rng.random() < .55 + .14 * d)
                d += w + rng.uniform(.10, .26)
    if size == 2:
        for _ in range(900):                                           # 一圈，越外面越稀
            x, z = rng.uniform(-R - 3.05, R + 3.05), rng.uniform(-R - 3.05, R + 3.05)
            off = max(abs(x), abs(z)) - R
            if off < 1.05 or min(abs(x), abs(z)) < .62 or rng.random() > (1.05 - .30 * off) * .30 or len(spots) > (82 if kind == 'capital' else 78):
                continue
            add(x, z, rng.uniform(.30, .46), rng.uniform(.24, .30), rng.choice((0, math.pi / 2)) + rng.uniform(-.25, .25), rng.random() < .82)
    return m


def fort(far=False):
    """關城：兩座夯土墩夾一道門，上面三層關樓。路沿著 z 穿過去，東西兩頭埋進山壁。"""
    m, rng = Mesh(), random.Random(35)
    X, Zh, up, h, H = 2.0, .78, .98, 1.55, 1.95
    L = .12
    for k in (-1, 1):                                                  # 兩邊的關牆
        a, b = sorted((k * .98, k * X))
        xs = cuts(a, b, .6 if not far else 3)
        z = lambda y: .52 - y * L
        for s in (-1, 1):
            low, mid, top = ([v3(x, y, s * z(max(y, 0))) for x in xs] for y in (DEEP, 0, h))
            grid(m, [low, mid], 'EARTH', .97, flip=s < 0, v=(0, 0, .03, .03) if s > 0 else (.03, .03, 0, 0))
            grid(m, [mid, top], 'EARTH', .97, flip=s < 0)
        grid(m, [[v3(x, h, z(h)) for x in xs], [v3(x, h, -z(h)) for x in xs]], 'PAVE', .97)
        q = [v3(k * X, 0, .52), v3(k * X, 0, -.52), v3(k * X, h, -z(h)), v3(k * X, h, z(h))]
        m.face(q if k > 0 else q[::-1], 'EARTH', .95)
        q = [v3(k * X, DEEP, .52), v3(k * X, DEEP, -.52), v3(k * X, 0, -.52), v3(k * X, 0, .52)]
        m.face(q if k > 0 else q[::-1], 'EARTH', .95, v=(0, 0, .03, .03) if k > 0 else (.03, .03, 0, 0))
        if not far:
            for s in (-1, 1):
                merlons(m, (a + (0 if k > 0 else .0), s * z(h)), (b, s * z(h)), h, rng, out=-s, tint=.97)
        # 墩臺：門洞一邊一座
        for s in (-1, 1):
            zz = lambda y: s * (Zh + .17 - y * L)
            px = lambda y: 1.06 - y * L * .5
            q = [v3(k * .34, 0, zz(0)), v3(k * px(0), 0, zz(0)), v3(k * px(up), up, zz(up)), v3(k * .34, up, zz(up))]
            b2 = [v3(k * .34, DEEP, zz(0)), v3(k * px(0), DEEP, zz(0)), q[1], q[0]]
            right = (k > 0) == (s > 0)
            m.face(q if right else q[::-1], 'EARTH')
            m.face(b2 if right else b2[::-1], 'EARTH', v=(0, 0, .03, .03) if right else (.03, .03, 0, 0))
        q = [v3(k * px(0), 0, Zh + .17), v3(k * px(0), 0, -Zh - .17), v3(k * px(H), H, -(Zh + .17 - H * L)), v3(k * px(H), H, Zh + .17 - H * L)]
        m.face(q if k > 0 else q[::-1], 'EARTH', .97)
        q2 = [v3(p[0], DEEP, p[2]) for p in q[:2]] + [q[1], q[0]]
        m.face(q2 if k > 0 else q2[::-1], 'EARTH', .97, v=(0, 0, .03, .03) if k > 0 else (.03, .03, 0, 0))
        e = Zh + .17 - up * L
        q = [v3(k * .34, DEEP, -Zh - .17), v3(k * .34, DEEP, Zh + .17), v3(k * .34, up, e), v3(k * .34, up, -e)]
        m.face(q if k > 0 else q[::-1], 'WOOD', .62, v=(.05, .05, .95, .95))
        if not far:
            for s in (-1, 1):
                a3, b3 = v3(k * .335, 0, s * .42), v3(k * .23, 0, s * .42 + .29 * (1 if s < 0 else -1))
                for a4, b4 in ((a3, b3), (b3, a3)):
                    m.face([a4, b4, b4 + v3(0, up - .06, 0), a4 + v3(0, up - .06, 0)], 'DOOR', .95, v=(0, 0, 1, 1), u=0)
    W, Z = 1.06 - H * L * .5, Zh + .17 - H * L
    for s in (-1, 1):
        e, f = Zh + .17 - up * L, 1.06 - up * L * .5
        q = [v3(-f, up, s * e), v3(f, up, s * e), v3(W, H, s * Z), v3(-W, H, s * Z)]
        m.face(q if s > 0 else q[::-1], 'EARTH')
        z0, z1 = sorted((s * (e - .02), s * (e + .05)))
        m.box((-.46, up - .07, z0), (.46, up + .05, z1), 'WOOD', .95, skip='')
        if not far:                                                     # 門上的排樑頭
            for x in cuts(-.40, .40, .16):
                m.box((x - .025, up + .09, z0), (x + .025, up + .14, z1 + .03 * (s > 0)), 'WOOD', .9, skip='z' if s > 0 else 'Z')
    m.face([v3(-.34, up, -e), v3(.34, up, -e), v3(.34, up, e), v3(-.34, up, e)], 'WOOD', .5)
    m.face([v3(-W, H, Z), v3(W, H, Z), v3(W, H, -Z), v3(-W, H, -Z)], 'PAVE', .97)
    y = FLOOR if not far else FLOOR + .03
    m.face([v3(-.34, y, 1.15), v3(.34, y, 1.15), v3(.34, y, 0), v3(-.34, y, 0)], 'PAVE', .9, v=(0, 0, 1, 1))
    m.face([v3(-.34, y, 0), v3(.34, y, 0), v3(.34, y, -1.15), v3(-.34, y, -1.15)], 'PAVE', .9, v=(1, 1, 0, 0))
    if not far:
        for s in (-1, 1):
            merlons(m, (-W, s * Z), (W, s * Z), H, rng, out=-s, tint=.97)
            merlons(m, (s * W, -Z + .07), (s * W, Z - .07), H, rng, out=-s, tint=.97)
    tower(m, 0, 0, H, 1.42, .84, far, 3, tall=.25, high=.34, over=.16)
    for k in (-1, 1):
        for s in (-1, 1) if not far else (-1,):
            flag(m, k * (W - .06), s * (Z - .06), H + .05, far, high=.8, big=1.1, turn=.5)
        tower(m, k * 1.66, 0, h, .36, .44, far, 1, tall=.20, high=.18, over=.09)
        if not far:                                                     # 前面的拒馬
            for s in (-1, 1):
                for x in (.62, .86):
                    c = v3(k * x, .05, s * 1.0)
                    for d in (-1, 1):
                        a, b = c + v3(-.11, -.1, d * .09), c + v3(.11, .16, d * -.09)
                        o = v3(.012, .0, .012)
                        m.face([a - o, b - o, b + o, a + o], 'WOOD', .8, v=(.2, .2, .5, .5))
                        m.face([a + o, b + o, b - o, a - o], 'WOOD', .8, v=(.5, .5, .2, .2))
    return m


def models():
    """檔名 → (做哪一級精細度的函式, 一起算遮蔽的鄰居)。"""
    out = {}
    for kind in ('capital', 'city'):
        for n in range(4):
            out[f'realm-{kind}-wall{n}'] = ((lambda far, k=kind, n=n: wall(k, n, far)), (lambda k=kind: town(k, 0, True)))
    out['realm-capital'] = ((lambda far: town('capital', 0, far)), (lambda: wall('capital', 1, True)))
    for look in range(3):
        out[f'realm-city{look + 1}'] = ((lambda far, i=look: town('city', i, far)), (lambda: wall('city', 1, True)))
    for kind in ('capital', 'city'):
        for n in (1, 2):
            out[f'realm-suburb-{kind}{n}'] = ((lambda far, k=kind, n=n: suburb(k, n, far)), (lambda k=kind: wall(k, 1, True)))
    out['realm-pass'] = (fort, None)
    return out
