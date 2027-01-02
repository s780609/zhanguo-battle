"""戰場的樹：柏、杉、松，槐、榆、櫟，柳樹和灌木。

樹冠不是一顆球，是許多小葉簇（puff）：每簇像一把邊緣有缺口的小傘，朝外、朝上撐開；簇和簇之間看得到枝幹。
每個點晃多少由位置決定（Mesh.wind），同一個地方的枝和葉才會一起動。
"""
import math

import numpy as np

from field_core import Mesh, match, mix, path, rgb, shade, smooth, taper, unit, v3


def sprig(m, at, out, along, long_, wide, low, top, heart, tone=1., lift=.3, fold=.28, soft=.55, under=.5):
    """一小簇葉子：中間有稜的菱形葉片，尖端翹起來，背面也封住。六個三角形，一棵樹有兩百多片。
    out 是朝外的方向，along 是葉尖指的方向（會壓平到和 out 垂直再翹起 lift）。"""
    at, out = np.asarray(at, float), unit(out)
    t = np.asarray(along, float)
    t = unit(t - out * (t @ out) + 1e-6)
    s = np.cross(out, t)
    t = unit(t + out * lift)
    a, b = m.any(.9, 1.12), m.any(.88, 1.12)
    tip, tail = at + t * long_ * .62 * a, at - t * long_ * .38
    ridge = at + out * long_ * fold + t * long_ * .04
    l, q = at + s * wide * .5 * a + t * long_ * m.any(-.04, .1), at - s * wide * .5 * b + t * long_ * m.any(-.04, .1)
    warm = np.array((1 + m.any(-.05, .07), 1, 1 + m.any(-.06, .03))) * tone * m.any(.92, 1.08)
    c_tip, c_mid, c_side, c_tail = mix(low, top, 1.04) * warm, mix(low, top, .68) * warm, mix(low, top, .46) * warm, mix(low, top, .12) * warm
    ro = (heart, soft)
    for side in (l, q):
        m.tri(ridge, tip, side, c_mid, c_tip, c_side, out, ro)
        m.tri(ridge, side, tail, c_mid, c_side, c_tail, out, ro)
    dark = mix(low, top, .15) * warm * under
    m.tri(tail, l, tip, dark, dark, dark * 1.3, -out)
    m.tri(tail, tip, q, dark, dark * 1.3, dark, -out)


PHI = (1 + 5 ** .5) / 2
ICO = np.array([unit(p) for p in [(-1, PHI, 0), (1, PHI, 0), (-1, -PHI, 0), (1, -PHI, 0), (0, -1, PHI), (0, 1, PHI), (0, -1, -PHI), (0, 1, -PHI), (PHI, 0, -1), (PHI, 0, 1), (-PHI, 0, -1), (-PHI, 0, 1)]])
FACES = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]


def blob(m, at, semi, low, top, heart, rough=.14, soft=.5, tone=1.):
    """一團二十面的葉子：近看是葉簇裡面的暗底，遠看就是整團樹葉。"""
    at, semi = np.asarray(at, float), np.asarray(semi, float)
    p = [at + d * semi * m.any(1 - rough, 1 + rough) for d in ICO]
    for f in FACES:
        j = m.any(.93, 1.07) * tone
        c = [mix(low, top, smooth(-.7, .9, ICO[k][1])) * j for k in f]
        m.tri(p[f[0]], p[f[1]], p[f[2]], *c, sum(ICO[k] for k in f), (heart, soft))


def crown(m, clumps, low, top, heart, sprigs, far, long_=.62, wide=.5, core=.8, tone=lambda p: 1., squash=.82, floor=-.5, hang=.35):
    """一團一團的樹冠。每團是 (中心, 半徑)：裡面一顆暗底，外面疊葉片；遠看只剩一顆。"""
    for c, R in clumps:
        c = np.asarray(c, float)
        if far:
            blob(m, c, (R * 1.04, R * squash * 1.04, R * 1.04), low, top, heart, .16, tone=tone(c))
            continue
        blob(m, c, (R * core, R * core * squash, R * core), low * .62, mix(low, top, .35), heart, tone=tone(c))
        turn = m.any(0, 6)
        for k in range(sprigs):      # 球面上平均分布，底下那一塊不長
            y = 1 - (1 - floor) * (k + .5) / sprigs
            a, q = turn + k * 2.39996 + m.any(-.2, .2), math.sqrt(max(0, 1 - y * y))
            d = v3(math.cos(a) * q, y, math.sin(a) * q)
            if d @ unit(c + d * R - heart) < -.3:      # 朝樹心那面看不到
                continue
            at = c + d * v3(R, R * squash, R) * m.any(.78, .96)
            e = m.any(0, 6.3)
            along = unit(c * v3(1, 0, 1) + d) * .8 + v3(math.cos(e), -hang, math.sin(e))
            sprig(m, at, unit(d + v3(0, .3, 0)), along, R * long_ * m.any(.8, 1.2), R * wide * m.any(.85, 1.15), low, top, heart, tone=tone(at))


# ---------------------------------------------------------------- 針葉

def cypress(far):
    """柏：一簇一簇往上竄的火焰形，整株像毛筆頭。"""
    m = Mesh(11)
    bark, low, top = rgb(0x5a3f30), rgb(0x264738), rgb(0x6c945f)
    H = 7.6
    wide = lambda t: 1.3 * (1 - t) ** .62 * smooth(-.25, .22, t)
    if far:
        m.limb([(0, -.3, 0), (.03, 1.6, .02)], [.26, .2], 4, bark * .85, bark)
        n, rows = 7, ((1.0, .62), (1.7, 1.26), (3.3, 1.12), (5.2, .78), (6.6, .36))
        rings = [[v3(math.cos(k * math.tau / n + i * .45) * q * m.any(.84, 1.12), y + m.any(-.14, .14), math.sin(k * math.tau / n + i * .45) * q * m.any(.84, 1.12)) for k in range(n)] for i, (y, q) in enumerate(rows)]
        col = lambda p: mix(low, top, .25 + .55 * p[1] / H) * m.any(.88, 1.08)
        for a, b in zip(rings, rings[1:]):
            for k in range(n):
                j = (k + 1) % n
                o = a[k] + b[j]
                o = v3(o[0], 0, o[2])
                m.tri(a[k], a[j], b[k], col(a[k]), col(a[j]), col(b[k]), o)
                m.tri(a[j], b[j], b[k], col(a[j]), col(b[j]), col(b[k]), o)
        for k in range(n):
            j = (k + 1) % n
            m.tri(rings[-1][k], rings[-1][j], v3(.05, H, 0), col(rings[-1][k]), col(rings[-1][j]), top, rings[-1][k] * v3(1, 0, 1) + v3(0, .3, 0))
            m.tri(rings[0][k], rings[0][j], v3(0, 1.05, 0), low * .5, low * .5, low * .4, (0, -1, 0))
    else:
        m.limb([(0, -.3, 0), (0, .3, 0), (.04, 1.5, .03)], (.34, .21, .17), 5, bark * .8, bark * 1.1, .5)
        n, rows = 6, ((.95, .5), (1.7, .9), (3.4, .82), (5.3, .5), (H - .9, .08))      # 裡面的暗底
        rings = [[v3(math.cos(k * math.tau / n + i * .5) * q, y, math.sin(k * math.tau / n + i * .5) * q) for k in range(n)] for i, (y, q) in enumerate(rows)]
        for a, b in zip(rings, rings[1:]):
            for k in range(n):
                j = (k + 1) % n
                o = (a[k] + b[j]) * v3(1, 0, 1)
                m.tri(a[k], a[j], b[k], *[mix(low, top, .1 + .3 * p[1] / H) for p in (a[k], a[j], b[k])], o)
                m.tri(a[j], b[j], b[k], *[mix(low, top, .1 + .3 * p[1] / H) for p in (a[j], b[j], b[k])], o)
        for k in range(n):
            m.tri(rings[0][k], rings[0][(k + 1) % n], v3(0, 1.1, 0), low * .5, low * .5, low * .4, (0, -1, 0))
        count = 66
        for i in range(count):      # 枝梢往外翹、往上竄，長短不齊，輪廓才毛
            t = ((i + .5) / count) ** .88
            a = i * 2.39996 + m.any(-.35, .35)
            y, q = .95 + t * (H - 2.1) + m.any(-.16, .16), wide(t) * m.any(.86, 1.02)
            d = v3(math.cos(a), 0, math.sin(a))
            size = mix(1.5, 1., t) * m.any(.78, 1.2)
            out = m.any(.15, .55) * (1 - .5 * t)      # 有的貼著、有的翹出來
            sprig(m, d * q + v3(0, y, 0), unit(d + v3(0, .3, 0)), d * out + v3(m.any(-.35, .35), 1, m.any(-.35, .35)), size, size * m.any(.42, .56), low, top, v3(0, y - .8, 0), tone=m.any(.86, 1.12) * (.88 + .24 * t), lift=m.any(.05, .35), fold=.12, soft=.75)
        for k in range(3):
            a = k * 2.09
            d = v3(math.cos(a), 0, math.sin(a))
            sprig(m, d * .1 + v3(0, H - .55, 0), d, (0, 1, 0), .95, .42, low, top, v3(0, H - 1, 0), lift=-.12, fold=.14)
    m.wind(lambda p: .05 * smooth(.3, 2, p[1]) + .34 * (p[1] / H) ** 1.6 + .05 * math.hypot(p[0], p[2]))
    return m


def bough(m, root, d, size, drop, low, top, far=False, tone=1.):
    """杉的一枝：中間有稜、兩邊往下垂、邊緣有缺口的一片羽葉。root 貼著樹幹。"""
    root, d = np.asarray(root, float), unit(d)
    side = unit(np.cross((0, 1, 0), d))
    at = lambda k, s, y: root + d * size * k + side * size * s + v3(0, y * size, 0)
    sag = lambda k: -drop * k * (.55 + .6 * k)
    w = m.any(.38, .46) * (1.15 if far else 1)
    spine = [at(0, 0, .12), at(.42, 0, sag(.42) + .15), at(.76, 0, sag(.76) + .08)]
    tip = at(1, m.any(-.05, .05), sag(1))
    dark, mid, lit = low * .95 * tone, mix(low, top, .5) * tone, top * tone
    for s in (-1, 1):
        if far:
            o = at(.5, s * w, sag(.5) - .10)
            m.tri(spine[0], spine[1], o, dark, mid, mid, (0, 1, 0))
            m.tri(spine[1], tip, o, mid, lit, mid, (0, 1, 0))
            continue
        j = m.any(.9, 1.1)
        o1, i1, o2 = at(.36 * j, s * w, sag(.36) - .12), at(.52, s * w * .56, sag(.52) - .03), at(.74 * j, s * w * .74, sag(.74) - .09)
        m.tri(spine[0], o1, spine[1], dark, lit, mid, (0, 1, 0))
        m.tri(spine[1], o1, i1, mid, lit, dark * 1.1, (0, 1, 0))
        m.tri(spine[1], i1, spine[2], mid, dark * 1.1, mid, (0, 1, 0))
        m.tri(spine[2], i1, o2, mid, dark * 1.1, lit, (0, 1, 0))
        m.tri(spine[2], o2, tip, mid, lit, lit * 1.05, (0, 1, 0))
        under, foot = low * .8, spine[0] - v3(0, .2 * size, 0)
        m.tri(foot, o1, i1, under, under, under, (0, -1, 0))
        m.tri(foot, i1, o2, under, under, under, (0, -1, 0))
        m.tri(foot, o2, tip, under, under, under, (0, -1, 0))


def fir(far):
    """杉：高而直，枝一輪一輪平伸再往下垂，輪和輪之間看得到樹幹。"""
    m = Mesh(23)
    bark, low, top = rgb(0x4f382b), rgb(0x23463a), rgb(0x649066)
    H = 9.2
    lean = lambda y: v3(.10 * math.sin(y * .5), 0, .07 * math.sin(y * .37 + 1))
    m.limb([lean(y) + v3(0, y, 0) for y in ((-.3, 3., H * .97) if far else (-.3, .35, 2.5, 5.5, H * .97))], (.3, .2, .01) if far else (.38, .23, .18, .11, .01), 3 if far else 4, bark * .85, bark * 1.2, 0 if far else .45)
    layers = 5 if far else 9
    for i in range(layers):
        t = i / (layers - 1)
        y = 2.05 + (H - 2.75) * t ** .96
        R = mix(2.25, .78, t ** .95)
        if far:      # 一圈鋸齒邊的斗笠
            n, rise = 6, mix(2.1, 1.5, t)
            turn, c = m.any(0, 6), lean(y)
            apex = c + v3(0, y + rise * .62, 0)
            pt = lambda k, q, h: c + v3(math.cos(turn + k * math.pi / n) * q, y + h, math.sin(turn + k * math.pi / n) * q)
            rim = [pt(k, R * (m.any(.95, 1.12) if k % 2 == 0 else .62), -.46 * R if k % 2 == 0 else -.14 * R) for k in range(2 * n)]
            tone = .9 + .2 * t
            for k in range(2 * n):
                j = (k + 1) % (2 * n)
                ca, cb = (mix(low, top, .8 if q % 2 == 0 else .15) * tone for q in (k, j))
                m.tri(apex, rim[k], rim[j], mix(low, top, .25) * tone, ca, cb, (rim[k] + rim[j]) / 2 - c - v3(0, y - 1, 0))
                if i == 0:
                    m.tri(c + v3(0, y, 0), rim[k], rim[j], low * .45, low * .5, low * .5, (0, -1, 0))
            continue
        n = (6, 6, 5, 5, 5, 4, 4, 3, 3)[i]
        turn = i * 1.1 + m.any(-.2, .2)
        for k in range(n):
            a = turn + k * math.tau / n + m.any(-.2, .2)
            d = v3(math.cos(a), 0, math.sin(a))
            r = R * m.any(.86, 1.1)
            bough(m, lean(y) + v3(0, y + m.any(-.13, .13), 0) - d * .03, d, r, mix(.50, .42, t) * m.any(.85, 1.15), low, top, tone=m.any(.9, 1.1) * (.9 + .2 * t))
    if not far:      # 梢頭
        for k in range(4):
            a = k * math.pi / 2 + .5
            d = v3(math.cos(a), 0, math.sin(a))
            c = lean(H)
            m.tri(c + v3(0, H, 0), c + d * .34 + v3(0, H - 1., 0), c + v3(math.cos(a + math.pi / 2), 0, math.sin(a + math.pi / 2)) * .34 + v3(0, H - 1., 0), top, mix(low, top, .6), mix(low, top, .5), d + v3(math.cos(a + 1.57), .3, math.sin(a + 1.57)))
    m.wind(lambda p: .04 * smooth(.3, 2, p[1]) + .26 * (p[1] / H) ** 1.7 + .09 * math.hypot(p[0], p[2]))
    return m


def pine(far):
    """松：樹幹歪扭，枝平伸，針葉一盤一盤攤開，像山水畫裡的松。"""
    m = Mesh(37)
    bark, low, top = rgb(0x6b4532), rgb(0x24482f), rgb(0x7aa259)
    p = [v3(*q) for q in ((0, -.3, 0), (.08, .45, .02), (.52, 1.9, .1), (.58, 3.3, -.12), (.02, 4.7, -.05), (-.28, 5.9, .08), (-.05, 6.7, .1))]
    m.limb([p[0], p[2], p[4], p[6]] if far else p, (.34, .26, .17, .02) if far else (.5, .33, .27, .22, .165, .1, .02), 3 if far else 7, bark * .78, bark * 1.25, 0 if far else .35)
    pads = ((2, (2.1, 3.3, .45), 1.28), (3, (-1.5, 4.0, -.75), 1.28), (3, (1.0, 4.65, 1.45), 1.12), (4, (1.1, 5.45, -1.2), 1.15), (4, (-1.45, 5.75, .9), 1.18), (6, (.05, 6.75, .05), 1.42))
    for i, (j, at, R) in enumerate(pads):
        at = v3(*at)
        if far:
            blob(m, at + v3(0, .08, 0), (R * 1.16, .5, R * 1.16), low, top, at - v3(0, .9, 0), .16, tone=.95 + i * .02)
            continue
        if i < 5:
            arm = path(p[j], at - v3(0, .1, 0), v3(0, -.2, 0), 4)
            m.limb(arm, taper(.145, .03, 4), 5, bark * .95, bark * 1.15)
            for s in (-1, 1):      # 分出去的小枝托著葉盤
                d = unit(np.cross(at - p[j], (0, 1, 0))) * s
                m.limb([arm[3], arm[3] + d * R * .62 + v3(0, .08, 0) + unit(at - p[j]) * .2], (.055, .015), 3, bark, bark * 1.1)
        heart = at - v3(0, .8, 0)
        blob(m, at, (R * 1.02, .36, R * 1.02), low * .62, mix(low, top, .3), heart, .1)
        n = 21
        for k in range(n):
            a, q = k * 2.39996 + i, math.sqrt((k + .5) / n)
            d = v3(math.cos(a), 0, math.sin(a))
            c = at + d * q * R * 1.02 + v3(0, .42 * math.sqrt(max(0, 1 - q * q)) + m.any(-.02, .08), 0)
            sprig(m, c, unit(d * q * .8 + v3(0, 1, 0)), d + v3(m.any(-.5, .5), 0, m.any(-.5, .5)), R * m.any(.52, .72), R * m.any(.34, .44), low, top, heart, tone=m.any(.9, 1.08) * (.94 + i * .02), lift=.25, fold=.26, under=.42)
    m.wind(lambda q: .03 * smooth(.3, 2, q[1]) + .12 * (q[1] / 7) ** 1.5 + .075 * max(0, math.hypot(q[0], q[2]) - .3))
    return m


# ---------------------------------------------------------------- 闊葉

def broad(seed, bark, low, top, trunk, r, fork, clumps, sprigs, height, squash=.82, flare=.45, sides=7, arm=.15, size=.62, wide=.5, bend=.25):
    """闊葉樹的共同做法：樹幹、從 fork（樹幹上第幾點）分出去的大枝、一團一團的葉子。"""
    def make(far):
        m = Mesh(seed)
        pts = [v3(*q) for q in trunk]
        if far:
            m.limb([pts[0], pts[len(pts) // 2], pts[-1]], (r[0] * .75, r[len(pts) // 2], .02), 4, bark * .82, bark * 1.1)
        else:
            m.limb(pts, r, sides, bark * .8, bark * 1.15, flare)
        heart = v3(0, sum(c[0][1] for c in clumps) / len(clumps) - .5, 0)
        tone = lambda p: .84 + .3 * smooth(heart[1] - 1.4, height, p[1])
        if not far:
            for i, (c, R) in enumerate(clumps):
                c, f = v3(*c), pts[fork[i % len(fork)]]
                if math.hypot(c[0], c[2]) < .5:
                    continue
                way = path(f, c + v3(0, R * .1, 0), v3(c[0] * bend * .5, -bend, c[2] * bend * .5), 3)
                m.limb(way, taper(arm, .02, 3), 5, bark * .95, bark * 1.1)
                out = unit(np.cross(c - f, (0, 1, 0)))
                m.limb([way[2], way[2] + out * R * .75 * (1 if i % 2 else -1) + v3(0, R * .45, 0)], (arm * .42, .012), 3, bark, bark * 1.1)
        crown(m, clumps, low, top, heart, sprigs, far, size, wide, squash=squash, tone=tone)
        m.wind(lambda p: .02 * smooth(.4, 2, p[1]) + .15 * (max(0, p[1]) / height) ** 1.5 + .045 * max(0, math.hypot(p[0], p[2]) - .3))
        return m
    return make


scholar = broad(41, rgb(0x5f4534), rgb(0x476c34), rgb(0xb0ce60),      # 槐：圓冠，枝條彎
                ((0, -.3, 0), (.02, .45, 0), (.14, 1.5, .06), (.02, 2.6, -.04), (.06, 4.6, 0)), (.48, .29, .23, .18, .03), (2, 3, 3),
                (((0, 5.35, 0), 1.3), ((1.5, 4.3, .5), 1.12), ((-1.35, 4.5, -.75), 1.12), ((.45, 4.15, -1.55), 1.05), ((-.55, 4.0, 1.5), 1.1), ((1.05, 5.15, -.75), .9), ((-1.05, 5.3, .75), .92)), 34, 6.5)
elm = broad(53, rgb(0x7d6a57), rgb(0x52742f), rgb(0xbccc60),           # 榆：高，枝往上張開像花瓶
            ((0, -.3, 0), (.02, .5, 0), (-.05, 1.7, .05), (.08, 3.2, 0), (0, 6.4, .05)), (.46, .27, .21, .17, .03), (2, 3, 3),
            (((1.25, 4.9, .6), 1.05), ((-1.25, 5.2, .35), 1.08), ((.2, 5.2, -1.3), 1.05), ((-.15, 6.2, .85), 1.1), ((.6, 7.0, -.35), 1.08), ((-.45, 7.55, -.1), .9)), 30, 8.5, squash=.98, arm=.13, bend=-.25)
oak = broad(67, rgb(0x574433), rgb(0x426530), rgb(0xa4bc54),           # 櫟：矮壯，枝粗、樹冠寬而平
            ((0, -.3, 0), (0, .5, 0), (-.12, 1.4, .05), (.05, 2.3, 0), (0, 4.6, 0)), (.62, .38, .31, .25, .03), (2, 2, 3),
            (((-.1, 5.0, -.1), 1.35), ((1.9, 3.75, .15), 1.12), ((-1.8, 3.9, .6), 1.15), ((.55, 3.6, -1.85), 1.08), ((-.85, 4.0, -1.6), 1.0), ((.75, 3.7, 1.8), 1.1), ((1.15, 4.75, .95), .92)), 34, 6.2, squash=.7, arm=.2)


def willow(far):
    """柳：矮胖的幹、往上分的大枝，柳條一綹一綹垂下來。"""
    m = Mesh(79)
    bark, low, top = rgb(0x63503c), rgb(0x5d7a33), rgb(0xbacd68)
    pts = [v3(*q) for q in ((0, -.3, 0), (.04, .45, 0), (.28, 1.5, .1), (.12, 2.8, 0), (.1, 4.2, 0))]
    m.limb([pts[0], pts[2], pts[4]] if far else pts, (.42, .27, .03) if far else (.58, .36, .29, .2, .03), 4 if far else 7, bark * .82, bark * 1.15, 0 if far else .4)
    clumps = (((.1, 5.0, 0), 1.15), ((1.35, 4.35, .45), .95), ((-1.2, 4.45, -.45), 1.0), ((.3, 4.3, -1.35), .9), ((-.35, 4.35, 1.3), .95))
    heart = v3(0, 3.6, 0)
    for i, (c, R) in enumerate(clumps):
        c = v3(*c)
        if not far and i:
            m.limb(path(pts[2 + i % 2], c, v3(0, .35, 0), 3), taper(.15, .02, 3), 5, bark, bark * 1.1)
        if far:
            blob(m, c, (R * 1.02, R * .7, R * 1.02), low * .9, top * .9, heart)
        else:
            blob(m, c, (R * .85, R * .52, R * .85), low * .6, mix(low, top, .3), heart)
            for k in range(16):
                a, q = k * 2.39996 + i, math.sqrt((k + .5) / 16)
                d = v3(math.cos(a), 0, math.sin(a))
                sprig(m, c + d * q * R * .9 + v3(0, R * .6 * math.sqrt(max(0, 1 - q * q)), 0), unit(d * q + v3(0, .8, 0)), d + v3(m.any(-.4, .4), -.6, m.any(-.4, .4)), R * m.any(.6, .8), R * m.any(.32, .42), low, top, heart, lift=-.1, fold=.2)
        n = (5 if i else 3) if far else (17 if i else 9)
        for k in range(n):      # 柳條：三段，越往下越窄；兩面都要看得到
            a = k * math.tau / n + m.any(-.16, .16) + i
            d = v3(math.cos(a), 0, math.sin(a))
            if i and d @ unit(c * v3(1, 0, 1)) < -.45:      # 樹心那側不垂
                continue
            long_ = m.any(1.7, 3.3) if not far else m.any(2.4, 3.1)
            a0 = c + d * R * m.any(.72, .98) + v3(0, R * m.any(.0, .25), 0)
            long_ = min(long_, a0[1] - .55)
            way = [a0, a0 + d * .24 - v3(0, long_ * .36, 0), a0 + d * .3 - v3(0, long_ * .72, 0), a0 + d * .24 - v3(0, long_, 0)]
            if far:
                way = [way[0], way[2], way[3]]
            s = v3(-d[2], 0, d[0]) * (.42 if far else m.any(.11, .17))
            wide = (1., .8, 0) if far else (.8, 1., .62, 0)
            shade_ = m.any(.86, 1.1)
            col = [mix(low, top, q) * shade_ for q in ((.5, .85, 1.) if far else (.35, .7, .95, 1.05))]
            sway = (0, .35, .55) if far else (0, .16, .4, .62)
            for e in range(len(way) - 1):
                A, B, C, D = way[e] - s * wide[e], way[e] + s * wide[e], way[e + 1] - s * wide[e + 1], way[e + 1] + s * wide[e + 1]
                for o in (d, -d):
                    k2 = 1 if o is d else .72
                    m.tri(A, B, D, col[e] * k2, col[e] * k2, col[e + 1] * k2, o, sway=(sway[e], sway[e], sway[e + 1]))
                    m.tri(A, D, C, col[e] * k2, col[e + 1] * k2, col[e + 1] * k2, o, sway=(sway[e], sway[e + 1], sway[e + 1]))
    m.wind(lambda p: .02 * smooth(.4, 2, p[1]) + .1 * (max(0, p[1]) / 6) ** 1.5 + .05 * max(0, math.hypot(p[0], p[2]) - .3))
    return m


# ---------------------------------------------------------------- 灌木

def bush(v):
    """0 圓圓一叢；1 散開的，枝條看得到，葉子偏黃。"""
    def make(far):
        m = Mesh(91 + v)
        bark = rgb(0x63493a)
        low, top = (rgb(0x3c6033), rgb(0x95b75a)) if v == 0 else (rgb(0x56692f), rgb(0xb6ba5e))
        heart = v3(0, .1, 0)
        if far:
            for at, semi in (((0, .42, 0), (.64, .6, .62)), ((.36, .28, .3), (.36, .36, .36)), ((-.38, .3, -.2), (.36, .38, .36))) if v == 0 else (((-.42, .6, .12), (.46, .5, .4)), ((.46, .56, .32), (.42, .46, .4)), ((.16, .68, -.44), (.4, .5, .4))):
                blob(m, at, semi, low, top, heart)
            m.limb([(0, -.1, 0), (0, .7, 0)], (.16, .01), 3, bark, bark)
        elif v == 0:
            blob(m, (0, .34, 0), (.6, .46, .58), low * .6, mix(low, top, .3), heart)
            for k in range(44):
                y = .97 - 1.0 * k / 43
                a, q = k * 2.39996, math.sqrt(1 - y * y)
                d = v3(math.cos(a) * q, y, math.sin(a) * q)
                sprig(m, v3(0, .34, 0) + d * v3(.62, .5, .6) * m.any(.9, 1.08), unit(d + v3(0, .25, 0)), d + v3(m.any(-.8, .8), m.any(-.3, .7), m.any(-.8, .8)), m.any(.3, .44), m.any(.2, .28), low, top, heart, tone=m.any(.92, 1.08))
        else:
            for k in range(7):
                a, q = k * 2.39996, .25 + .5 * math.sqrt(k / 6)
                end = v3(math.cos(a) * q, 1.05 - .5 * q + m.any(-.08, .1), math.sin(a) * q)
                m.limb([(math.cos(a) * .06, -.08, math.sin(a) * .06), end * v3(.6, .55, .6), end], (.04, .03, .01), 3, bark, bark * 1.2)
                for e in range(8):      # 每枝一小把
                    b = e * 2.39996 + k
                    d = v3(math.cos(b), .35 + .5 * (e == 0), math.sin(b))
                    sprig(m, end * mix(.72, 1, (e % 3) / 2) + d * .14, unit(d), d * .5 + v3(math.cos(a), .5, math.sin(a)) * .6 + v3(m.any(-.3, .3), 0, m.any(-.3, .3)), m.any(.38, .5), m.any(.26, .34), low, top, heart, lift=.2, tone=m.any(.9, 1.1), under=.8)
        m.wind(lambda p: .16 * smooth(.05, 1.1, p[1]))
        return m
    return make


def finish(make, **k):
    def both():
        near, far = (shade(make(f), 0., **k) for f in (False, True))
        return [near, match(near, far)]
    return both


def models():
    leaf = dict(near=.5, far=2.6, dim=.34, deep=.38)
    return {'field-pine0': finish(cypress, **leaf), 'field-pine1': finish(fir, **leaf), 'field-pine2': finish(pine, **leaf),
            'field-leaf0': finish(scholar, **leaf), 'field-leaf1': finish(elm, **leaf), 'field-leaf2': finish(oak, **leaf), 'field-willow': finish(willow, **leaf),
            'field-bush0': finish(bush(0), near=.3, far=1.2, dim=.4, deep=.3), 'field-bush1': finish(bush(1), near=.3, far=1.2, dim=.4, deep=.3)}
