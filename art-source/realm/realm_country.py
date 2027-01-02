"""城和資源地以外的東西：圍城營、三種村落、渡口。座標和材料的規則見 realm_core.py。

面朝 +z（北），鏡頭平常從南邊看過來。村落全圖有幾千個，遠看那一級只留牆、屋頂和一塊空地。
渡口的船是種類 7：高低從水面量起，不跟著地面走，也就不會被岸邊的坡抬起來。"""
import math
import random

import numpy as np

import realm_sites
from realm_core import FOOT, Mesh, roof, spin, unit, v3
from realm_parts import STRAW, flag, granary, home, own
from realm_sites import COATS, FLAT, blob, heap, nag, pile, rod, sheet

AFLOAT, FIELD = 7, 3
GREYED = np.array((.78, .88, .92))         # 泡過水、曬過太陽的木頭，比新木頭灰
DIRT = np.array((.84, .78, .70))
HEMP = [np.array(c) for c in ((.98, .95, .88), (.88, .83, .74), (.78, .70, .59), (.92, .88, .82), (.70, .60, .48))]      # 麻布、皮子


def quad(m, pts, out, row, tint=1.0, **k):
    """四邊形或三角形，繞的方向照 out（大概朝哪邊）自己決定。v、uv、normals 跟著點的順序倒。"""
    p = [np.asarray(q, float) for q in pts]
    n = sum((np.cross(p[i] - p[0], p[i + 1] - p[0]) for i in range(1, len(p) - 1)), np.zeros(3))
    if n @ np.asarray(out, float) < 0:
        p = p[::-1]
        k = {a: (b[::-1] if a in ('v', 'uv', 'normals') else b) for a, b in k.items()}
    m.face(p, row, tint, **k)


def patch(m, pts, y, row, tint, kind=FLAT):
    """遠看的一塊平地：整片一個多邊形，貼圖拉開一點。pts 從上面看順時針。"""
    x, z = np.array(pts).T
    m.face([v3(a, y, b) for a, b in pts], row, tint, kind=kind, uv=[(a - x.min(), .05 + .9 * (b - z.min()) / (z.max() - z.min())) for a, b in pts])


# ---------------------------------------------------------------- 圍城營

R = 2.72            # 木柵離中心多遠
DOOR = .37          # 營門的半寬


def palisade(m, a, b, out, far):
    """一排削尖的圓木，柵腳堆土。a 到 b（x, z），out 是外面的方向。"""
    a, b, out = v3(a[0], 0, a[1]), v3(b[0], 0, b[1]), v3(out[0], 0, out[1])
    d, L = unit(b - a), np.linalg.norm(b - a)
    cut = max(1, round(L / (2.4 if far else 1.0)))
    for i in range(cut):
        p, q = a + d * L * i / cut, a + d * L * (i + 1) / cut
        if far:                                                         # 一道牆，兩面加頂
            for s in (1, -1):
                quad(m, [p + v3(0, FOOT, 0), q + v3(0, FOOT, 0), q + v3(0, .44, 0) - out * .03, p + v3(0, .44, 0) - out * .03], out * s, 'LOG', 1.1, v=(.1, .1, .9, .9))
            continue
        for s, wide, high in ((1, .20, .11), (-1, .26, .15)):           # 外面的土坡、裡面站人的土臺
            quad(m, [p + out * s * wide + v3(0, -.1, 0), q + out * s * wide + v3(0, -.1, 0), q + out * s * .03 + v3(0, high, 0), p + out * s * .03 + v3(0, high, 0)], out * s + v3(0, 1, 0), 'PAVE', DIRT * .95, v=(.1, .1, .45, .45), kind=FLAT)
    if far:
        return
    n = round(L / .21)
    w = L / n
    for i in range(n):
        c = a + d * w * (i + .5)
        rng = own(c[0], c[2])
        h, tint = .44 + rng.uniform(-.035, .045), rng.uniform(1.15, 1.5)
        c = c + out * rng.uniform(-.012, .012)
        k = [c - d * w * .52, c + d * w * .52, c + out * .085, c - out * .06]       # 左、右、外、裡
        top = [h - .09, h - .09, h - .09, h - .09]
        tip = c + v3(0, h + .05, 0)
        s0 = rng.random() * 2
        for p, q, o in ((0, 2, out - d), (2, 1, out + d), (1, 0, -out)):
            low = [k[p] + v3(0, FOOT if o @ out < 0 else -.05, 0), k[q] + v3(0, FOOT if o @ out < 0 else -.05, 0)]
            quad(m, low + [k[q] + v3(0, top[q], 0), k[p] + v3(0, top[p], 0)], o, 'LOG', tint, uv=[(s0, .1), (s0, .8), (s0 + .5, .8), (s0 + .5, .1)])
            quad(m, [k[p] + v3(0, top[p], 0), k[q] + v3(0, top[q], 0), tip], o + v3(0, .3, 0), 'WOOD', 1.45, v=(.2, .7, .45))


def lookout(m, x, z, far):
    """望樓：四根斜柱、交叉的撐木、圍著欄板的臺子、草頂、一面旗。"""
    h, a, b = 1.22, .25, .185
    at = v3(x, 0, z)
    legs = [(at + v3(i * a, FOOT, j * a), at + v3(i * b, h, j * b)) for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for p, q in legs:
        rod(m, p, q, .034, 'LOG', 3, 1.05)
    if not far:
        mix = lambda k, y: legs[k][0] + (legs[k][1] - legs[k][0]) * ((y - FOOT) / (h - FOOT))
        for k in range(4):
            e = (k + 1) % 4
            rod(m, mix(k, .10), mix(e, 1.02), .017, 'LOG', 3, 1.2)
            rod(m, mix(e, .10), mix(k, 1.02), .017, 'LOG', 3, 1.2)
    w = .27
    m.box((x - w, h, z - w), (x + w, h + .045, z + w), 'WOOD', 1.0, skip='y' if far else '', top='WOOD')
    for sx, sz in ((0, -1), (0, 1), (-1, 0), (1, 0)):                   # 欄板
        o, d = v3(sx, 0, sz), v3(sz, 0, -sx)
        c = at + o * (w - .01) + v3(0, h + .045, 0)
        for s in (1,) if far else (1, -1):
            e = c - o * (.022 if s < 0 else 0)
            quad(m, [e - d * w, e + d * w, e + d * w + v3(0, .15, 0), e - d * w + v3(0, .15, 0)], o * s, 'DOOR', 1.15, v=(.1, .1, .8, .8))
    for i, j in ((0, 0),) if far else ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        rod(m, at + v3(i * (w - .03), h, j * (w - .03)), at + v3(i * (w - .03), h + .42, j * (w - .03)), .02, 'LOG', 3, 1.1)
    o = w + .09
    roof(m, x - o, x + o, z - o, z + o, h + .40, .25, o - .03, 'THATCH', own(x, z).choice(STRAW), 'x', .03, 0)
    flag(m, x, z, h + .62, far, .52, 1.0, .35)


def tent(m, x, z, far, turn=0.0, w=.50, l=.46, h=.35, tint=None):
    """兵的帳篷：麻布或皮子搭在一根橫木上，門朝南。turn = 0 時橫木南北向。"""
    rng = own(x, z)
    tint = (rng.choice(HEMP) if tint is None else tint) * rng.uniform(.94, 1.04)
    S = lambda a, y, b: spin(v3(a, y, b), turn) + v3(x, 0, z)
    low, n = .07, 1 if far else 2
    zs = [-l / 2 + l * i / n for i in range(n + 1)]
    top = [h - (.025 if 0 < i < n else 0) for i in range(n + 1)]
    if far:
        low, w = FOOT, w * (1 + (low - FOOT) / (h - low))
    off = rng.random() * 3
    for s in (-1, 1):
        o = S(s, .8, 0) - S(0, 0, 0)
        for i in range(n):
            quad(m, [S(s * w / 2, low, zs[i]), S(s * w / 2, low, zs[i + 1]), S(0, top[i + 1], zs[i + 1]), S(0, top[i], zs[i])], o, 'PLASTER', tint, uv=[(off + zs[i], .08), (off + zs[i + 1], .08), (off + zs[i + 1], .95), (off + zs[i], .95)])
        if not far:
            quad(m, [S(s * w / 2 * .96, FOOT, zs[0]), S(s * w / 2 * .96, FOOT, zs[-1]), S(s * w / 2, low, zs[-1]), S(s * w / 2, low, zs[0])], S(s, 0, 0) - S(0, 0, 0), 'PLASTER', tint * .8, v=(0, 0, .2, .2))
    for s in (-1, 1):
        e = s * l / 2
        if far:
            quad(m, [S(-w / 2, low, e), S(w / 2, low, e), S(0, h, e)], S(0, 0, s) - S(0, 0, 0), 'PLASTER', tint * .92, v=(0, 0, .9))
        else:
            quad(m, [S(-w / 2, FOOT, e), S(w / 2, FOOT, e), S(w / 2, low, e), S(0, h, e), S(-w / 2, low, e)], S(0, 0, s) - S(0, 0, 0), 'PLASTER', tint * .92, v=(0, 0, .2, .9, .2))
    if far:
        return
    e = -l / 2 - .004                                                   # 掀開的門，裡面是暗的
    quad(m, [S(-.085, 0, e), S(.085, 0, e), S(0, h * .80, e)], S(0, 0, -1) - S(0, 0, 0), 'COAL', .25, v=(.3, .3, .7))
    quad(m, [S(.085, 0, e - .002), S(.17, .01, e - .05), S(0, h * .80, e - .002)], S(0, 0, -1) - S(0, 0, 0), 'PLASTER', tint * 1.05, v=(.1, .1, .8))


def command(m, x, z, far):
    """中軍大帳：方帳，帳頂和簷邊染國色，門口一對旗。"""
    w, l, tall, over = 1.25, .92, .36, .09
    for (ax, az), (bx, bz), o in (((-1, -1), (1, -1), (0, 0, -1)), ((1, -1), (1, 1), (1, 0, 0)), ((1, 1), (-1, 1), (0, 0, 1)), ((-1, 1), (-1, -1), (-1, 0, 0))):
        p, q = v3(x + ax * w / 2, 0, z + az * l / 2), v3(x + bx * w / 2, 0, z + bz * l / 2)
        quad(m, [p + v3(0, FOOT, 0), q + v3(0, FOOT, 0), q + v3(0, tall, 0), p + v3(0, tall, 0)], o, 'PLASTER', HEMP[0], v=(0, 0, 1, 1))
    def ring(hx, hz, y):
        return [v3(x - hx, y, z - hz), v3(x + hx, y, z - hz), v3(x + hx, y, z + hz), v3(x - hx, y, z + hz)]
    A, B, C = ring(w / 2 + over, l / 2 + over, tall - .03), ring(w / 2 * .66, l / 2 * .50, tall + .17), ring(w / 2 * .42, .012, tall + .42)
    rings = [(A, B, 'PLASTER', HEMP[0], False), (B, C, 'CLOTH', 1.0, True)]
    for a, b, row, tint, dyed in rings:
        for i in range(4):
            j, mid = (i + 1) % 4, v3(x, 0, z)
            out = (a[i] + a[j]) / 2 - mid
            quad(m, [a[i], a[j], b[j], b[i]], v3(out[0], .8, out[2]), row, tint, v=(.1, .1, .9, .9), dyed=dyed)
    for i in range(4):                                                  # 簷邊垂下來的一圈
        j = (i + 1) % 4
        out = (A[i] + A[j]) / 2 - v3(x, 0, z)
        for s in (1,) if far else (1, -1):
            quad(m, [A[i] - v3(0, .085, 0), A[j] - v3(0, .085, 0), A[j], A[i]], v3(out[0], 0, out[2]) * s, 'CLOTH', .9, v=(.1, .1, .8, .8), dyed=True)
    if far:
        return
    e = z - l / 2 - .004
    quad(m, [v3(x - .14, 0, e), v3(x + .14, 0, e), v3(x + .14, .28, e), v3(x - .14, .28, e)], (0, 0, -1), 'COAL', .25, v=(.3, .3, .7, .7))
    for s in (-1, 1):                                                   # 兩邊撩起來的門簾、撐簷的柱子
        quad(m, [v3(x + s * .14, 0, e - .004), v3(x + s * .22, .01, e - .03), v3(x + s * .15, .28, e - .004)], (0, 0, -1), 'PLASTER', HEMP[0] * .95, v=(.1, .1, .8))
        for k in (-1, 1):
            rod(m, (x + s * (w / 2 + .05), FOOT, z + k * (l / 2 + .05)), (x + s * (w / 2 + .05), tall, z + k * (l / 2 + .05)), .018, 'LOG', 3, .95)
    rod(m, C[0] + v3(-.05, .0, .012), C[1] + v3(.05, .0, .012), .016, 'LOG', 4, 1.0)


def fire(m, x, z, far):
    """營火：一圈炭和石頭，中間一點火光。"""
    heap(m, x, z, .10, .05, 'COAL', .55, 5 if far else 6, rings=1)
    if not far:
        for k in range(3):
            a = math.tau * k / 3 + x
            rod(m, (x + math.cos(a) * .12, .03, z + math.sin(a) * .12), (x - math.cos(a) * .02, .10, z - math.sin(a) * .02), .014, 'LOG', 3, .7)
    r, h = .05, .13
    for k in range(3):
        a, b = math.tau * k / 3, math.tau * (k + 1) / 3
        p, q = v3(x + r * math.cos(a), .04, z + r * math.sin(a)), v3(x + r * math.cos(b), .04, z + r * math.sin(b))
        quad(m, [p, q, v3(x, h, z)], (p + q) / 2 - v3(x, 0, z), 'GLOW', .8, v=(.2, .2, .9), kind=2)


def ladder(m, x, z, length, turn, y=.05, far=False):
    """做好放著的攻城梯。"""
    S = lambda a, b, h=0: spin(v3(a, y + h, b), turn) + v3(x, 0, z)
    for s in (-1, 1):
        rod(m, S(-length / 2, s * .09), S(length / 2, s * .09), .022, 'LOG', 3 if far else 4, 1.35)
    if not far:
        n = round(length / .17)
        for i in range(n):
            a = -length / 2 + length * (i + .5) / n
            rod(m, S(a, -.1, .012), S(a, .1, .012), .013, 'LOG', 3, 1.5)


def horse_line(m, x0, x1, z, far):
    """拴馬的橫木和幾匹馬。"""
    for x in (x0, x1) if far else np.linspace(x0, x1, 3):
        rod(m, (x, FOOT, z), (x, .26, z), .022, 'LOG', 3, 1.0)
    rod(m, (x0, .23, z), (x1, .23, z), .016, 'LOG', 3, 1.15)
    for i, x in enumerate(np.linspace(x0 + .15, x1 - .15, 2 if far else 3)):
        nag(m, x, z - .22, math.pi / 2 + (.12 if i % 2 else -.1), COATS[(i * 2 + 1) % len(COATS)], True, i % 2 == 0)


def camp(far):
    """圍城營，6 × 6：木柵、四角望樓、一列列帳篷、中軍大帳、馬、糧草、做到一半的攻城梯。營門朝南和朝北。"""
    m = Mesh()
    G = R + .05
    if far:
        for a, b in ((-G, 0), (0, G)):
            for c, d in ((-G, 0), (0, G)):
                patch(m, [(a, c), (a, d), (b, d), (b, c)], .05, 'PAVE', DIRT)
    else:
        sheet(m, [(-G, -G), (-G, G), (G, G), (G, -G)], .02, 'PAVE', DIRT, sink=0)
    for a, b, out in (((-R, -R), (-DOOR - .06, -R), (0, -1)), ((DOOR + .06, -R), (R, -R), (0, -1)), ((R, -R), (R, R), (1, 0)), ((R, R), (DOOR + .06, R), (0, 1)), ((-DOOR - .06, R), (-R, R), (0, 1)), ((-R, R), (-R, -R), (-1, 0))):
        palisade(m, a, b, out, far)
    for s in (-1, 1):                                                   # 營門：兩根高柱、一道橫樑，門扇往裡開
        for k in (-1, 1):
            rod(m, (k * (DOOR + .04), FOOT, s * R), (k * (DOOR + .04), .80, s * R), .05, 'LOG', 3 if far else 5, 1.0, caps=not far)
            if not far:
                for side in (-1, 1):
                    quad(m, [(k * (DOOR + .01 + side * .012), .02, s * (R - .03)), (k * (DOOR + .01 + side * .012), .02, s * (R - .25)), (k * (DOOR + .01 + side * .012), .42, s * (R - .25)), (k * (DOOR + .01 + side * .012), .42, s * (R - .03))], (k * side, 0, 0), 'DOOR', 1.1, v=(.05, .05, .9, .9))
                if s > 0:
                    continue
                x, z = k * .66, s * (R + .24)                            # 門外的拒馬
                for d in (-.09, .09):
                    for e in (-1, 1):
                        rod(m, (x + d, -.05, z - e * .07), (x + d, .17, z + e * .07), .012, 'LOG', 3, 1.3)
                rod(m, (x - .16, .06, z), (x + .16, .06, z), .018, 'LOG', 3, 1.0)
        rod(m, (-DOOR - .14, .68, s * R), (DOOR + .14, .68, s * R), .035, 'LOG', 3 if far else 5, 1.1, caps=not far)
    for x, z in ((-2.3, -2.3), (2.3, -2.3), (2.3, 2.3), (-2.3, 2.3)):
        lookout(m, x, z, far)
    command(m, 0, .78, far)
    for s in (-1, 1):
        flag(m, s * .92, .12, 0, far, 1.05, 1.35, .3)
    flag(m, 0, 1.50, 0, far, 1.05, 1.7, .25)
    for s in (-1, 1):
        for x in (.72, 1.33, 1.94):
            for z in (-1.72, -1.10, -.48, .14):
                if x > 1.9 and z < -1.7:
                    continue
                j = own(x * s, z)
                tent(m, s * x + j.uniform(-.03, .03), z + j.uniform(-.03, .03), far, j.uniform(-.06, .06))
    if not far:
        fire(m, 0, -1.05, far)
    horse_line(m, .95, 2.05, 1.75, far)                                 # 東北角：馬、草料、糧
    for x, z, r in ((1.15, 2.3, .17), (1.6, 2.32, .15)):
        heap(m, x, z, r, r * 1.5, 'THATCH', np.array((.92, .82, .64)), 5 if far else 6, .05, .72)
    for x, z in ((1.45, .85), (1.85, .88)):
        granary(m, x, z, .14, far)
    pile(m, -1.95, 1.55, .85, far, 1, math.pi / 2, .085)                 # 西北角：木料和攻城梯
    for i, z in enumerate((1.45,) if far else (1.45, 1.75)):
        ladder(m, -1.22, z, 1.05, .05 * (i - 1), .05 + .03 * i, far)
    return m


# ---------------------------------------------------------------- 村落

def yard(m, pts, far, tint=DIRT, row='PAVE'):
    """村裡踩實的空地。"""
    if far:
        patch(m, pts[::max(1, len(pts) // 6)], .04, row, tint)
    else:
        sheet(m, pts, .014, row, tint, sink=.05)


def hedge(m, pts, far, high=.075):
    """籬笆：編的樹枝，兩面看得到。"""
    if far:
        return
    for a, b in zip(pts, pts[1:]):
        a, b = v3(a[0], 0, a[1]), v3(b[0], 0, b[1])
        side = np.cross(unit(b - a), (0, 1, 0))
        k = own(a[0], b[2]).uniform(.85, 1.1)
        for s in (1, -1):
            quad(m, [a + v3(0, FOOT, 0), b + v3(0, FOOT, 0), b + v3(0, high, 0), a + v3(0, high, 0)], side * s, 'THATCH', np.array((.66, .58, .46)) * k, v=(0, 0, .5, .5))


def garden(m, x0, x1, z0, z1, far):
    """菜畦，跟田一樣照季節變。"""
    if far:
        patch(m, [(x0, z0), (x0, z1), (x1, z1), (x1, z0)], .05, 'CROP0', 1.0, FIELD)
    else:
        sheet(m, [(x0, z0), (x0, z1), (x1, z1), (x1, z0)], .024, 'CROP0', 1.0, kind=FIELD, sink=.02)


def well(m, x, z, far):
    """水井：木井欄、轆轤架。"""
    if far:
        return
    for s in (-1, 1):
        m.box((x - .075, FOOT, z + s * .06 - .012), (x + .075, .07, z + s * .06 + .012), 'WOOD', 1.0, skip='y')
        m.box((x + s * .06 - .012, FOOT, z - .05), (x + s * .06 + .012, .07, z + .05), 'WOOD', 1.05, skip='yzZ')
        rod(m, (x + s * .085, FOOT, z), (x + s * .085, .2, z), .01, 'LOG', 3, 1.0)
    rod(m, (x - .1, .19, z), (x + .1, .19, z), .012, 'LOG', 3, 1.1)
    m.face([v3(x - .05, .03, z + .05), v3(x + .05, .03, z + .05), v3(x + .05, .03, z - .05), v3(x - .05, .03, z - .05)], 'COAL', .15, v=(.3, .3, .6, .6))


def rick(m, x, z, r, far):
    """草垛。遠看省掉。"""
    if not far:
        heap(m, x, z, r, r * 1.7, 'THATCH', np.array((.98, .86, .62)), 7, .06, .74)


def hamlet1(far):
    """圍著打穀場的村子：七八戶，鬆鬆散散，大多坐北朝南，場上有草垛、圓倉和井。"""
    m = Mesh()
    yard(m, blob(-.02, .02, .86, .74, 14, random.Random(2), .24), far)
    for x, z, w, l, t, old in ((-.60, .66, .46, .28, .10, 1), (.06, .82, .40, .27, -.07, 1), (.66, .62, .44, .28, .05, 1), (-.84, .06, .38, .26, math.pi / 2 + .14, 1),
                               (.80, .02, .40, .27, -.16, 0), (-.56, -.56, .44, .27, -.10, 1), (.52, -.66, .42, .27, .16, 1)):
        home(m, x, z, w, l, far, bool(old), t, .19 if far else None)
    if not far:
        for x, z, t in ((-.24, .58, math.pi / 2), (.90, -.34, math.pi / 2 + .2), (-.10, -.84, .1)):        # 灶房、柴房
            home(m, x, z, .23, .19, far, True, t, .13)
        granary(m, .36, .36, .10, far)
        granary(m, -.44, .14, .08, far)
    rick(m, .22, -.34, .12, far)
    rick(m, .42, -.26, .09, far)
    rick(m, -.96, -.40, .10, far)
    well(m, -.14, .02, far)
    hedge(m, [(-.92, .46), (-.94, .90), (-.30, .96)], far)
    hedge(m, [(.24, -.90), (.84, -.86), (.86, -.58)], far)
    return m


def hamlet2(far):
    """沿著一條土路的村子：兩排屋子，屋後是菜畦。"""
    m = Mesh()
    yard(m, [(-1.05, -.17), (-1.04, .16), (-.4, .20), (.4, .17), (1.04, .19), (1.05, -.14), (.4, -.19), (-.4, -.18)], far)
    for x, z, w, l, t, old in ((-.78, .42, .42, .27, .04, 1), (-.27, .40, .38, .27, -.06, 0), (.24, .44, .40, .28, .05, 1), (.76, .41, .42, .27, -.04, 1),
                               (-.60, -.42, .44, .27, -.05, 1), (.02, -.44, .40, .27, .06, 1)):
        home(m, x, z, w, l, far, bool(old), t, .19 if far else None)
    garden(m, -.95, -.15, .68, 1.02, far)
    garden(m, .36, 1.0, -.92, -.34, far)
    if not far:
        home(m, -.05, .82, .24, .19, far, True, math.pi / 2, .13)
        home(m, -.96, -.70, .26, .20, far, True, math.pi / 2, .13)
        granary(m, .30, .80, .085, far)
    rick(m, -.28, -.78, .11, far)
    rick(m, .56, .74, .10, far)
    well(m, .36, -.06, far)
    hedge(m, [(-1.0, .62), (-1.0, 1.06), (-.12, 1.06), (-.12, .96)], far)
    hedge(m, [(.30, -.96), (1.05, -.96), (1.05, -.30)], far)
    return m


def hamlet3(far):
    """一戶人家：正屋、兩邊廂房、牛棚，籬笆圍著院子，旁邊三塊田。"""
    m = Mesh()
    yard(m, [(-.92, -.42), (-.95, .62), (.28, .66), (.30, -.40)], far)
    home(m, -.34, .46, .62, .31, far, True, .0, .22)
    home(m, -.74, .02, .40, .26, far, True, math.pi / 2, .18)
    home(m, .10, .02, .38, .25, far, False, math.pi / 2, .18)
    garden(m, .42, 1.06, .18, .95, far)
    garden(m, .42, 1.06, -.72, .08, far)
    garden(m, -.85, .26, -1.05, -.56, far)
    if far:
        return m
    granary(m, .20, .46, .10, far)
    rick(m, -.66, -.28, .12, far)
    rick(m, -.44, -.34, .09, far)
    for s in (-1, 1):                                                   # 牛棚
        for k in (-1, 1):
            rod(m, (.06 + s * .15, FOOT, -.30 + k * .08), (.06 + s * .15, .16, -.30 + k * .08), .012, 'LOG', 3, 1.0)
    roof(m, -.14, .26, -.42, -.18, .15, .07, 0, 'THATCH', STRAW[1], 'x', .02, 0)
    nag(m, -.20, -.10, .5, (.36, .24, .16), True, True)
    well(m, -.30, .12, far)
    hedge(m, [(-.44, -.46), (-.98, -.46), (-.98, .70), (.34, .70), (.34, -.46), (-.16, -.46)], far)
    return m


# ---------------------------------------------------------------- 渡口

def boat(m, x, z, turn, length, wide, far, roofed):
    """平底木船：船底是平的，兩頭翹起來，方頭方尾。y 從水面量起。"""
    start, n = len(m.faces), 2 if far else 6
    S = lambda a, y, b: spin(v3(a, y, b), turn) + v3(x, 0, z)
    st = []
    for i in range(n + 1):
        t = -1 + 2 * i / n
        w, up = wide / 2 * (1 - .36 * abs(t) ** 2.6), abs(t)
        top, low = .085 + .075 * up ** 2.4, -.05 + .10 * up ** 3
        st.append((t * length / 2 * (1 - .0 * up), w, top, low, max(.014, low + .018), t * length / 2 * .88))
    off = float(own(x, z).random() * 2)
    row = lambda p, q, a, b: dict(uv=[(off + p[0], a), (off + q[0], a), (off + q[0], b), (off + p[0], b)])
    for p, q in zip(st, st[1:]):
        for s in (-1, 1):
            o = S(s, 0, 0) - S(0, 0, 0)
            # 外舷、船舷的頂、內舷
            quad(m, [S(s * p[1] * .80, p[3], p[5]), S(s * q[1] * .80, q[3], q[5]), S(s * q[1], q[2], q[0]), S(s * p[1], p[2], p[0])], o, 'WOOD', GREYED * 1.1, **row(p, q, .06, .94))
            quad(m, [S(s * p[1], p[2], p[0]), S(s * q[1], q[2], q[0]), S(s * (q[1] - .018), q[2], q[0]), S(s * (p[1] - .018), p[2], p[0])], (0, 1, 0), 'WOOD', GREYED * 1.25, **row(p, q, .45, .6))
            quad(m, [S(s * p[1] * .76, p[4], p[5]), S(s * q[1] * .76, q[4], q[5]), S(s * (q[1] - .018), q[2], q[0]), S(s * (p[1] - .018), p[2], p[0])], -o, 'WOOD', GREYED * 1.1, **row(p, q, .06, .94))
        quad(m, [S(-p[1] * .76, p[4], p[5]), S(p[1] * .76, p[4], p[5]), S(q[1] * .76, q[4], q[5]), S(-q[1] * .76, q[4], q[5])], (0, 1, 0), 'WOOD', GREYED * 1.3, uv=[(off + p[0], .1), (off + p[0], .9), (off + q[0], .9), (off + q[0], .1)])
    for e, s in ((st[0], -1), (st[-1], 1)):                             # 方頭方尾，裡外兩面
        o = S(0, 0, s) - S(0, 0, 0)
        quad(m, [S(-e[1] * .80, e[3], e[5]), S(e[1] * .80, e[3], e[5]), S(e[1], e[2], e[0]), S(-e[1], e[2], e[0])], o, 'WOOD', GREYED * .85, v=(.1, .1, .8, .8))
        quad(m, [S(-e[1] * .78, e[4], e[5] - s * .004), S(e[1] * .78, e[4], e[5] - s * .004), S(e[1], e[2], e[0] - s * .004), S(-e[1], e[2], e[0] - s * .004)], -o, 'WOOD', GREYED * .8, v=(.1, .1, .8, .8))
    if not far:
        for t in (-.62, .62) if roofed else (-.55, .0, .55):            # 橫著的坐板
            w = wide / 2 * .90
            a, b = t * length / 2 - .03, t * length / 2 + .03
            quad(m, [S(-w, .074, a), S(w, .074, a), S(w, .074, b), S(-w, .074, b)], (0, 1, 0), 'WOOD', GREYED * 1.3, v=(.3, .3, .6, .6))
            for e, s in ((a, -1), (b, 1)):
                quad(m, [S(-w, .05, e), S(w, .05, e), S(w, .074, e), S(-w, .074, e)], S(0, 0, s) - S(0, 0, 0), 'WOOD', GREYED * .9, v=(.3, .3, .5, .5))
        rod(m, S(wide * .30, .10, -length * .42), S(wide * .62, .19, length * .30), .010, 'LOG', 3, 1.5)        # 篙
        rod(m, S(0, .20, length * .36), S(.05, -.05, length * .66), .012, 'LOG', 3, 1.35)                       # 尾櫓
        quad(m, [S(.03, .05, length * .55), S(.07, .05, length * .55), S(.075, -.06, length * .67), S(.03, -.06, length * .67)], S(0, .5, 1) - S(0, 0, 0), 'WOOD', GREYED * 1.2, v=(.3, .3, .6, .6))
        quad(m, [S(.03, .05, length * .55), S(.07, .05, length * .55), S(.075, -.06, length * .67), S(.03, -.06, length * .67)], S(0, -.5, -1) - S(0, 0, 0), 'WOOD', GREYED * .8, v=(.3, .3, .6, .6))
    if roofed:                                                          # 竹篾編的拱篷
        k, a, b, r = 3 if far else 6, -length * .17, length * .20, wide * .47
        arc = [(math.cos(math.pi * i / k) * r, .075 + math.sin(math.pi * i / k) * .15) for i in range(k + 1)]
        for (x0, y0), (x1, y1) in zip(arc, arc[1:]):
            o = S((x0 + x1) / 2, (y0 + y1) / 2 - .075, 0) - S(0, 0, 0)
            u0, u1 = .1 + .8 * abs(x0) / r, .1 + .8 * abs(x1) / r
            for s in (1, -1):
                quad(m, [S(x0, y0, a), S(x1, y1, a), S(x1, y1, b), S(x0, y0, b)], o * s, 'THATCH', np.array((.70, .62, .54)) * (1 if s > 0 else .45), uv=[(off + a, u0), (off + a, u1), (off + b, u1), (off + b, u0)])
    elif not far:                                                       # 幾袋糧、兩個陶甕
        for a, b, c in ((-.045, -.16, 1.0), (.04, -.13, .9), (.0, .17, .95)):
            lo, hi = S(a, 0, b), None
            m.box((lo[0] - .042, .016, lo[2] - .034), (lo[0] + .042, .082, lo[2] + .034), 'PLASTER', HEMP[1] * c, skip='y', turn=turn + a * 5, at=(lo[0], lo[2]))
    m.faces[start:] = [f[:6] + (AFLOAT,) for f in m.faces[start:]]


def jar(m, x, z, r, far):
    if far:
        return
    for a, b, y0, y1 in ((.7, 1.0, FOOT, r * 1.1), (1.0, .45, r * 1.1, r * 2.1)):
        rod(m, (x, y0, z), (x, y1, z), r * a, 'COAL', 6, np.array((.80, .62, .48)), r1=r * b)
    m.face([v3(x + r * .45 * math.cos(-math.tau * i / 6), r * 2.1, z + r * .45 * math.sin(-math.tau * i / 6)) for i in range(6)], 'COAL', .2, v=[.5 + .1 * math.sin(i) for i in range(6)])


def ferry(far):
    """渡口，3 × 2：木碼頭朝 +z 伸進水裡，兩條平底船，岸上一座等船的草棚和貨。原點在岸邊。"""
    m = Mesh()
    deck, half, z0, z1 = .15, .17, -.34, 1.18
    ground = blob(0, -.48, 1.42, .46, 16, random.Random(8), .10)
    if far:
        patch(m, ground[::2], .04, 'PAVE', DIRT)
    else:
        sheet(m, ground, .014, 'PAVE', DIRT, sink=.05)
    if far:
        for a, b in ((z0, .4), (.4, z1)):
            m.box((-half, deck - .05, a), (half, deck, b), 'WOOD', GREYED * 1.1, skip='zy')
        m.box((-.36, deck - .05, z1 - .30), (.36, deck + .001, z1), 'WOOD', GREYED * 1.1, skip='y')
    else:
        rng = random.Random(4)
        n = 17
        for i in range(n):                                              # 一塊一塊橫鋪的板子，長短不一
            a, b = z0 + (z1 - z0) * i / n, z0 + (z1 - z0) * (i + .88) / n
            w = (.36 if b > z1 - .28 else half) + rng.uniform(-.012, .02)
            k, lift = rng.uniform(.9, 1.35), rng.uniform(0, .006)
            m.box((-w, deck - .022, a), (w, deck + lift, b), 'WOOD', GREYED * k, skip='y', v=(.25, .4))
        for s in (-1, 1):                                               # 底下兩根長樑
            m.box((s * half * .72 - .018, deck - .065, z0), (s * half * .72 + .018, deck - .022, z1 - .02), 'WOOD', GREYED * .7, skip='yY')
        m.box((-.33, deck - .062, z1 - .17), (.33, deck - .022, z1 - .12), 'WOOD', GREYED * .7, skip='yY')
    posts = [(s * (half + .012), z, .10) for z in ((.02, .78) if far else (.02, .40, .78)) for s in (-1, 1)] + [(s * .35, z, .17) for z in ((1.15,) if far else (.92, 1.15)) for s in (-1, 1)]
    for x, z, up in posts:
        rod(m, (x, -1.1, z), (x, deck + up, z), .027, 'LOG', 3 if far else 6, .95, caps=not far)
    if not far:                                                         # 欄杆的繩子，和繫船的纜
        for s in (-1, 1):
            for a, b in ((.02, .40), (.40, .78)):
                for p, q, y0, y1 in ((a, (a + b) / 2, .215, .175), ((a + b) / 2, b, .175, .215)):
                    rod(m, (s * (half + .012), y0, p), (s * (half + .012), y1, q), .007, 'LOG', 3, 1.6)
    boat(m, .62, .74, .06, 1.02, .30, far, False)
    boat(m, -.84, .78, -.42, 1.10, .33, far, True)
    x, z = -.92, -.52                                                   # 草棚
    for i in (-1, 1):
        for j in (-1, 1):
            rod(m, (x + i * .27, FOOT, z + j * .15), (x + i * .27, .32, z + j * .15), .02, 'LOG', 3 if far else 5, .95)
    roof(m, x - .38, x + .38, z - .27, z + .27, .30, .17, 0, 'THATCH', STRAW[0], 'x', .03, 0 if far else 1)
    if not far:
        q = [v3(x - .38, .272, z - .27), v3(x + .38, .272, z - .27), v3(x + .38, .272, z + .27), v3(x - .38, .272, z + .27)]
        m.face(q, 'WOOD', GREYED * .45, v=(.3, .3, .6, .6))
        m.box((x - .2, .07, z + .02), (x + .2, .09, z + .09), 'WOOD', GREYED * 1.2, skip='y')
        for s in (-1, 1):
            m.box((x + s * .15 - .012, FOOT, z + .03), (x + s * .15 + .012, .07, z + .08), 'WOOD', GREYED * .9, skip='yY')
    home(m, .98, -.58, .44, .28, far, True, .08, .20)                   # 船家的屋子
    for a, b, t, y in ((.44, -.34, .2, 0), (.55, -.30, -.1, 0), (.50, -.42, .5, 0), (.495, -.33, .1, .07)):      # 等著上船的糧袋
        if not far:
            m.box((a - .05, y if y else FOOT, b - .036), (a + .05, y + .07, b + .036), 'PLASTER', HEMP[own(a, b).randrange(3)], skip='y', turn=t, at=(a, b))
    for a, b, r in ((-.42, -.36, .045), (-.34, -.44, .04), (-.50, -.46, .05)):
        jar(m, a, b, r, far)
    if not far:
        rod(m, (-.30, FOOT, -.16), (-.30, .16, -.16), .026, 'LOG', 6, .9, caps=True)        # 岸上的繫船樁
        rod(m, (.32, FOOT, -.14), (.32, .15, -.14), .026, 'LOG', 6, .9, caps=True)
    return m


MODELS = {'realm-camp': camp, 'realm-hamlet1': hamlet1, 'realm-hamlet2': hamlet2, 'realm-hamlet3': hamlet3, 'realm-ferry': ferry}


def make(f, far):
    realm_sites.FAR = far
    return f(far)


def models():
    return {k: ((lambda far, f=f: make(f, far)), None) for k, f in MODELS.items()}
