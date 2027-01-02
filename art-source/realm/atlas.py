"""大地圖模型的圖集：顏色和法線各一張，寬 1024、高 2048。

每一列是一種材料，左右可以一直接下去，上下只用自己那一列。版築的層、瓦壟、木柱這些結構是程式畫的，
斑駁取自 Poly Haven 的照片（CC0）。一列一列的高都是 8 的倍數，縮小三次以內各列不會互相沾色。

ROWS 也是模型貼圖座標的根據（realm_core.py 用），改了高度要把模型全部重做。
"""
import json
import os
import urllib.request

import numpy as np
from PIL import Image

SIZE, HIGH = 1024, 2048       # 寬、高
# 名稱、幾個像素高、實際多高（單位，一單位一公里）、橫的一張圖有多長（單位）。由下往上排，顏色相近的放一起
ROWS = [
    ('EARTH', 192, 1.8, 6.4),       # 夯土牆
    ('PAVE', 128, .9, 6.4),         # 踩實的土：街道、走道、臺面
    ('PLASTER', 64, .4, 4.0),       # 抹泥的牆
    ('MUDWALL', 96, .48, 2.2),      # 民居的牆：木柱、門、窗。下面六成是埋在地下的
    ('THATCH', 128, .5, 4.0),       # 茅草頂
    ('WOOD', 48, .2, 4.0),          # 木板、樑
    ('HALL', 96, .36, 3.6),         # 殿堂的正面：朱柱、格扇
    ('DOOR', 48, .5, 8.0),          # 城門的門板，兩扇一組，一組 .5
    ('EAVE', 24, .06, 2.6),         # 簷口一排瓦當
    ('RIDGE', 32, .1, 4.0),         # 屋脊
    ('TILE', 128, .5, 4.0),         # 灰陶瓦
    ('CLOTH', 40, .4, 4.0),         # 旗布，灰階，遊戲裡染國色
    # 以下是資源地用的
    ('ROCK', 192, 1.6, 6.4),        # 石山
    ('COAL', 64, .5, 3.2),          # 炭、礦石、碎石堆
    ('CROP0', 96, .9, 6.0),         # 田，春夏秋冬四列一樣高，遊戲照季節往上移幾列
    ('CROP1', 96, .9, 6.0),
    ('CROP2', 96, .9, 6.0),
    ('CROP3', 96, .9, 6.0),
    ('SALT', 64, .5, 3.2),          # 鹽堆、結晶的鹽
    ('BRINE', 96, .9, 5.4),         # 鹽池的水
    ('COAT', 48, .5, 2.0),          # 馬毛，灰階，顏色在頂點上
    ('LOG', 64, .35, 2.4),          # 樹皮
    ('END', 32, .16, 5.12),         # 鋸斷的那一面，一格一個年輪
    ('GLOW', 32, .2, 6.4),          # 爐火
    ('GRASS', 48, .9, 6.4),         # 踩禿的草地
]
PHOTOS = ('reed_roof_04', 'clay_plaster', 'excavated_soil_wall', 'weathered_brown_planks', 'grey_roof_tiles_02', 'rough_linen', 'dirt_floor', 'rock_face_03')
BURIED = .6         # 民居的牆埋在地下的部分佔幾成
HERE = os.path.dirname(os.path.abspath(__file__))
CACHE = os.path.join(HERE, 'cache')          # 下載的照片，不進 git


def rows():
    """名稱 → (v 的下緣, v 的上緣, 實際多高, 一張圖多長)"""
    out, y = {}, 0
    for name, h, tall, wide in ROWS:
        out[name] = (y / HIGH, (y + h) / HIGH, tall, wide)
        y += h
    assert y == HIGH, y
    return out


def photo(name):
    """照片的顏色，0 到 1，第 0 列在下面。"""
    path = os.path.join(CACHE, name + '.jpg')
    if not os.path.exists(path):
        os.makedirs(CACHE, exist_ok=True)
        ask = lambda u: urllib.request.urlopen(urllib.request.Request(u, headers={'User-Agent': 'curl/8'})).read()
        files = json.loads(ask(f'https://api.polyhaven.com/files/{name}'))
        open(path, 'wb').write(ask(files['Diffuse']['1k']['jpg']['url']))
    return np.asarray(Image.open(path).convert('RGB'), float)[::-1] / 255


def noise(rng, h, w, cell):
    """平滑的亂數，左右接得起來，平均 0，大約 -1 到 1。cell 是 (多高, 多寬) 一格。"""
    a = rng.normal(size=(max(2, round(h / cell[0]) + 2), max(2, round(w / cell[1]))))
    y, x = np.linspace(0, a.shape[0] - 1.001, h), np.arange(w) * a.shape[1] / w
    i, j = y.astype(int), x.astype(int)
    f, g = y - i, x - j
    f, g = (f * f * (3 - 2 * f))[:, None], (g * g * (3 - 2 * g))[None]
    k = (j + 1) % a.shape[1]
    return ((a[i][:, j] * (1 - g) + a[i][:, k] * g) * (1 - f) + (a[i + 1][:, j] * (1 - g) + a[i + 1][:, k] * g) * f) * .9


def grain(name, h, scale=1, at=0):
    """照片的深淺：除掉平均值，1 是不變。"""
    p = photo(name)
    q = np.asarray(Image.fromarray((p * 255).astype(np.uint8)).resize((SIZE, round(SIZE * scale)), Image.LANCZOS), float)
    q = np.roll(q, -at, 0)
    q = q[np.arange(h) % q.shape[0]]
    return q / q.mean((0, 1))


rgb = lambda *c: np.array(c, float) / 255


def paint(name, h, rng):
    """一列的 (顏色 h×1024×3, 高低 h×1024，單位是像素)。"""
    W, y, x = SIZE, np.arange(h)[:, None] + .5, np.arange(SIZE)[None] + .5
    c, z = np.ones((h, W, 3)), np.zeros((h, W))
    mul = lambda k: c * np.asarray(k)[..., None] if np.ndim(k) == 2 else c * k

    def bays(n):
        """平均分成 n 間：第幾間、離左邊幾個像素、一間多寬。"""
        w = W / n
        return (x // w).astype(int).repeat(h, 0), (x % w).repeat(h, 0), w

    if name == 'EARTH':
        c = rgb(204, 176, 132) * (.5 + .5 * grain('excavated_soil_wall', h) ** .8) * (.6 + .4 * grain('dirt_floor', h))
        edge = [0]
        while edge[-1] < h - 6:
            edge.append(edge[-1] + rng.uniform(6.6, 9.6))
        edge[-1] = h
        wavy = noise(rng, h, W, (999, 90)) * .9
        for i, (a, b) in enumerate(zip(edge, edge[1:])):        # 一層一層的版築
            t = (y + wavy - a) / (b - a)
            on = (t >= 0) & (t < 1)
            tone = 1 + rng.uniform(-.075, .075) + .03 * noise(rng, h, W, (999, 60))
            shade = tone * (1 - .24 * np.exp(-((t - .02) / .10) ** 2)) * (1 + .07 * np.exp(-((t - .9) / .12) ** 2))
            c = np.where(on[..., None], mul(shade), c)
            z = np.where(on, 1.6 * np.sqrt(np.clip(1 - (2 * np.clip(t, 0, 1) - 1) ** 4, 0, 1)), z)
            if i % 4 == 2:                                      # 夾棍孔，每四層一排
                n = 24
                for k in range(n):
                    px, py = (k + .5 * (i % 8 == 2) + rng.uniform(-.12, .12)) * W / n, (a + b) / 2
                    d = np.maximum(np.abs((x - px + W / 2) % W - W / 2), np.abs(y - py)) 
                    c, z = mul(1 - .62 * np.clip(2.7 - d, 0, 1)), z - 2 * np.clip(2.7 - d, 0, 1)
        c = mul(1 + .07 * noise(rng, h, W, (70, 130)) + .05 * noise(rng, h, W, (200, 18)))      # 大片的斑、雨水往下流的痕
        c = mul(.80 + .20 * np.clip(y / 50, 0, 1) ** .7)                                        # 牆腳潮
    elif name == 'PAVE':
        c = rgb(214, 190, 148) * (.3 + .7 * grain('dirt_floor', h)) * (1 + .05 * noise(rng, h, W, (20, 60)))[..., None]
    elif name == 'PLASTER':
        c = rgb(212, 192, 156) * (.4 + .6 * grain('clay_plaster', h)) * (1 + .06 * noise(rng, h, W, (24, 40)))[..., None]
        c = mul(.82 + .18 * np.clip(y / 20, 0, 1))
    elif name == 'MUDWALL':
        g = BURIED * h                                                                          # 地面在這一列
        c = rgb(212, 192, 156) * (.4 + .6 * grain('clay_plaster', h)) * (1 + .07 * noise(rng, h, W, (24, 40)))[..., None]
        c = mul(.72 + .28 * np.clip((y - g) / 12, 0, 1))
        k, at, w = bays(16)
        plank = rgb(112, 84, 60) * (.5 + .5 * grain('weathered_brown_planks', h))
        kind = np.array([0, 1, 2, 1, 0, 0, 1, 2, 0, 1, 0, 2, 1, 0, 2, 1])[k]                     # 0 牆、1 窗、2 門
        mid, up = np.abs(at - w / 2), np.broadcast_to(y - g, (h, W))
        window, door = (kind == 1) & (mid < 13) & (np.abs(up - 19) < 7), (kind == 2) & (mid < 14) & (up < 28)
        for on, rim, bars in ((window, (mid > 10.5) | (np.abs(up - 19) > 5), (at - w / 2) % 6 < 2), (door, (mid > 11.5) | (up > 25), np.abs(at - w / 2) < 1)):
            inside = rgb(30, 23, 18) if on is window else plank * .72
            c = np.where(on[..., None], np.where(rim[..., None], plank * 1.05, np.where(bars[..., None], plank * (.95 if on is window else .45), inside)), c)
            z = np.where(on, np.where(rim, 1.5, -1.5), z)
        post = (at < 3.5) | (at > w - 3.5) | (up > h - g - 6)                                    # 木柱和簷下的樑
        c, z = np.where(post[..., None], plank, c), np.where(post, 2.5, z)
        c = mul(1 - .45 * np.clip((y - (h - 12)) / 12, 0, 1))                                    # 屋簷下的暗
    elif name == 'THATCH':
        p = photo('reed_roof_04')[40:900]
        p = np.asarray(Image.fromarray((p * 255).astype(np.uint8)).resize((W, h * 2), Image.LANCZOS), float)[:h]
        blend = np.clip(np.minimum(x, W - x) / 60, 0, 1)[..., None]                              # 左右接起來
        p = p * blend + np.roll(p, W // 2, 1) * (1 - blend)
        c = rgb(196, 176, 134) * (p / p.mean((0, 1))) ** .9
        step = 25.6
        t = ((y + 3.5 * noise(rng, h, W, (999, 22))) % step) / step                              # 一層壓一層，下緣是亮的、縫是黑的
        c = mul(.86 + .18 * np.clip(t * 4, 0, 1) - .10 * t)
        c = mul(1 + .09 * noise(rng, h, W, (40, 70)) + .06 * noise(rng, h, W, (90, 5)))
        z = 1.8 * (1 - t) * np.clip(t * 5, 0, 1) + .8 * noise(rng, h, W, (60, 3))
    elif name == 'WOOD':
        c = rgb(136, 102, 72) * (.3 + .7 * grain('weathered_brown_planks', h))
        line = (y % 12) < 1.6
        c, z = mul(np.where(line, .45, 1) * np.ones((1, W))), np.where(line, -1.5, 0) * np.ones((1, W))
    elif name == 'HALL':
        k, at, w = bays(16)
        up, mid = np.broadcast_to(y, (h, W)), np.abs(at - w / 2)
        red, dark = rgb(158, 66, 46) * (.6 + .4 * grain('weathered_brown_planks', h)), rgb(44, 30, 24)
        wall = rgb(222, 206, 174) * (1 + .05 * noise(rng, h, W, (20, 30)))[..., None]
        leaf = (np.isin(k % 4, (1, 2))) & (up < 62)                                              # 格扇門，中間兩間
        grid = ((at - w / 2) % 8 < 2) | (up % 8 < 2)
        c = np.where(leaf[..., None], np.where((grid & (up > 24))[..., None], red * .95, np.where((up > 24)[..., None], dark, red * .62)), wall)
        window = ~leaf & (mid < 17) & (np.abs(up - 46) < 12)
        c = np.where(window[..., None], np.where((((at - w / 2) % 7 < 2.4) | (mid > 14))[..., None], red * .9, dark), c)
        z = np.where(leaf | window, -2, 0)
        beam, sill = (up > h - 22) | ((up > 62) & (up < 69)), up < 9
        c, z = np.where(beam[..., None], red * 1.02, c), np.where(beam, 2, z)
        paintd = (up > h - 17) & (up < h - 9)                                                   # 樑上彩繪：青白相間
        c = np.where((paintd & ((x + y) % 16 < 8))[..., None], rgb(150, 150, 128), np.where(paintd[..., None], rgb(70, 92, 88), c))
        c, z = np.where(sill[..., None], rgb(150, 138, 118), c), np.where(sill, 3, z)
        side = np.minimum(at, w - at)
        post = side < 5.5                                                                       # 朱柱，圓的
        c = np.where(post[..., None], red * (1.25 - .07 * side ** 1.3)[..., None], c)
        z = np.where(post, 3 + np.sqrt(np.clip(36 - side ** 2, 0, 36)), z)
        c = mul(1 - .5 * np.clip((y - (h - 26)) / 26, 0, 1))
    elif name == 'DOOR':
        k, at, w = bays(16)
        up = np.broadcast_to(y, (h, W))
        c = rgb(108, 78, 54) * (.4 + .6 * grain('weathered_brown_planks', h).mean(0, keepdims=True))
        line = (at % 8 < 1.3) | (np.abs(at - w / 2) < 1.5)
        c, z = mul(np.where(line, .4, 1)), np.where(line, -1.5, 0.)
        band = (np.abs(up % 16 - 8) < 2.2)
        nail = np.hypot(at % 8 - 4, up % 16 - 8) < 2.1
        c, z = np.where(band[..., None], c * .8, c), z + band
        c, z = np.where(nail[..., None], rgb(168, 138, 78), c), z + 2. * nail
    elif name == 'EAVE':
        k, at, w = bays(36)
        d = np.hypot(at - w / 2, (y - h * .5) * 1.0)
        c = np.broadcast_to(rgb(58, 52, 47), (h, W, 3)).copy()
        disc = d < 9.6
        c, z = np.where(disc[..., None], rgb(140, 136, 128) * (1 - .25 * ((d > 5) & (d < 7)))[..., None], c), np.where(disc, 3 - .5 * ((d > 5) & (d < 7)), 0)
    elif name == 'RIDGE':
        t = (y - h / 2) / (h / 2)
        c = rgb(160, 155, 146) * (1 + .08 * noise(rng, h, W, (30, 20)))[..., None] * (.5 + .5 * grain('grey_roof_tiles_02', h).mean(2, keepdims=True))
        line = (x % 32 < 2) | (np.abs(np.abs(t) - .5) < .07)
        c, z = mul(np.where(line, .6, 1)), np.where(line, -1.5, 0.) + 5 * np.sqrt(np.clip(1 - t ** 2, 0, 1))
    elif name == 'TILE':
        n = 80
        k, at, w = bays(n)
        course = 128 / 7
        t = (y % course) / course
        r = np.abs(at / w - .5) * 2                                                             # 0 是筒瓦正中，1 是板瓦的溝底
        tube = r < .56
        z = np.where(tube, 2.6 * np.sqrt(np.clip(1 - (r / .56) ** 2, 0, 1)) + 1.5, 1.5 * (1 - (1 - r) / .44) ** 2) + 1.3 * (1 - t)
        tone = rng.normal(0, .07, (8, n, 2))[(y // course).astype(int).repeat(W, 1), k, tube.astype(int)]
        c = np.where(tube[..., None], rgb(172, 167, 157), rgb(134, 129, 121)) * (1 + tone)[..., None]
        c = c * (.35 + .65 * grain('grey_roof_tiles_02', h, .5).mean(2, keepdims=True))
        c = mul((1 - .22 * np.exp(-(t / .09) ** 2)) * np.where(tube, 1.08 - .36 * r, .74 + .36 * np.clip((r - .56) / .44, 0, 1)))
        c = mul(1 + .09 * noise(rng, h, W, (60, 70)))
        moss = np.clip(noise(rng, h, W, (40, 60)) - .7, 0, 1)[..., None] * .35
        c = c * (1 - moss) + rgb(104, 104, 70) * moss
    elif name == 'CLOTH':
        c = np.full((h, W, 3), .80) * (.3 + .7 * grain('rough_linen', h).mean(2, keepdims=True))
        fold = np.sin(x / W * 2 * np.pi * 32 + .8 * noise(rng, h, W, (30, 40)))
        c, z = mul(1 + .13 * fold), 2.5 * fold
        rim = (y < 4) | (y > h - 4)
        c = mul(np.where(rim, .62, 1) * np.ones((1, W)))
    elif name == 'ROCK':
        c = rgb(146, 134, 118) * grain('rock_face_03', h, .5) ** .9
        layer = noise(rng, h, W, (9, 200))                                                       # 橫的岩層
        c = mul(1 + .13 * layer + .08 * noise(rng, h, W, (50, 60)))
        z = 5 * grain('rock_face_03', h, .5).mean(2) + 1.6 * layer
    elif name == 'COAL':
        c = np.ones((h, W, 3)) * .5
        for _ in range(2600):                                                                    # 一塊一塊的碎塊，灰階，顏色在頂點上
            px, py, q = rng.uniform(0, W), rng.uniform(0, h), rng.uniform(1.8, 4.6)
            i, j = np.arange(int(py - 5), int(py + 6)), np.arange(int(px - 5), int(px + 6))
            d = np.maximum(np.abs(i[:, None] - py) + .5 * np.abs(j[None] - px), np.abs(j[None] - px)) / q
            on, ii, jj = d < 1, np.clip(i, 0, h - 1)[:, None], (j % W)[None]
            tone = rng.uniform(.42, .95)
            c[ii, jj] = np.where(on[..., None], tone * (1.05 - .35 * d[..., None]), c[ii, jj])
            z[ii, jj] = np.where(on, 3 * (1 - d * d) + tone, z[ii, jj])
    elif name.startswith('CROP'):
        season = int(name[-1])
        soil = rgb(122, 100, 76) * (.3 + .7 * grain('dirt_floor', h))
        n = 12                                                                                  # 幾壟
        t = np.abs((y * n / h + .10 * noise(rng, h, W, (999, 30))) % 1 - .5) * 2                 # 0 是壟的正中
        leaf = np.clip(.5 + .5 * noise(rng, h, W, (2.2, 2.6)) + .3 * noise(rng, h, W, (3, 9)), 0, 1)
        col, wide, patch = (((112, 136, 60), .55, .9), ((66, 92, 40), .95, .55), ((178, 142, 74), .98, .45), ((158, 134, 98), .42, .9))[season]      # 新綠、深綠、金黃、麥茬
        on = np.clip((wide - t + (leaf - .5) * patch) * 5, 0, 1)
        crop = rgb(*col) * (.62 + .62 * leaf)[..., None] * (1 + .08 * noise(rng, h, W, (40, 70)))[..., None]
        if season == 2:                                                                         # 麥穗，亮的小點
            crop = crop * (1 + .25 * (rng.random((h, W)) > .86))[..., None]
        c = soil * (1 - on[..., None]) + crop * on[..., None]
        c = mul(1 - .18 * np.clip(t - .5, 0, 1))
        z = on * (1.2 + 2.2 * leaf) + 1.4 * (1 - t)
    elif name == 'SALT':
        c = rgb(240, 237, 228) * (1 + .035 * noise(rng, h, W, (6, 8)) + .03 * noise(rng, h, W, (2, 2)))[..., None]
        z = .8 * noise(rng, h, W, (4, 4)) + .5 * noise(rng, h, W, (2, 2))
    elif name == 'BRINE':
        big, fine = noise(rng, h, W, (22, 40)), noise(rng, h, W, (4, 6))
        crust = np.clip((big + .45 * fine - .05) * 2.2, 0, 1)[..., None]                         # 池邊結起來的白殼
        c = rgb(104, 124, 124) * (1 + .05 * big)[..., None] * (1 - crust) + rgb(206, 200, 188) * (1 + .03 * fine)[..., None] * crust
        z = 1.1 * crust[..., 0]
    elif name == 'COAT':
        c = mul(.86 + .05 * noise(rng, h, W, (14, 30)) + .035 * noise(rng, h, W, (8, 1.5)))
    elif name == 'LOG':
        b = noise(rng, h, W, (3, 26)) + .6 * noise(rng, h, W, (2, 9))
        c = rgb(138, 110, 82) * (1 + .20 * b)[..., None] * (.6 + .4 * grain('weathered_brown_planks', h))
        z = 1.8 * b
    elif name == 'END':
        k, at, w = bays(32)
        d = np.hypot(at - w / 2, y - h / 2) + .5 * noise(rng, h, W, (6, 6))
        ring = .5 + .5 * np.sin(d * 2.4 + k)
        c = np.where((d < 13)[..., None], rgb(218, 186, 136) * (.84 + .16 * ring - .012 * d)[..., None], rgb(120, 94, 68))
    elif name == 'GLOW':
        hot = np.clip(.72 + .22 * noise(rng, h, W, (8, 10)) + .14 * noise(rng, h, W, (3, 4)), 0, 1)
        c = np.stack([np.clip(hot * 1.5, 0, 1), hot ** 1.9 * .86, hot ** 5 * .5], -1)
    elif name == 'GRASS':
        t = np.clip(.5 + .6 * noise(rng, h, W, (14, 24)) + .25 * noise(rng, h, W, (3, 4)), 0, 1)[..., None]
        c = (rgb(112, 108, 74) * (1 - t) + rgb(140, 124, 98) * t) * (.4 + .6 * grain('dirt_floor', h))
    return np.clip(c, 0, 1), np.broadcast_to(z, (h, W)) + 0.


def normal(z):
    """高低換成法線：r 往右、g 往上、b 朝外。左右接得起來，上下不跨到別列。"""
    dx = (np.roll(z, -1, 1) - np.roll(z, 1, 1)) / 2
    dy = np.gradient(z, axis=0)
    n = np.stack([-dx, -dy, np.full_like(z, 2.2)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def build():
    """(顏色, 法線)，都是 2048×1024×3 的 uint8，第 0 列是 v = 0。"""
    color, bump = [], []
    for i, (name, h, _, _) in enumerate(ROWS):
        c, z = paint(name, h, np.random.default_rng(350 + i))
        color.append(c)
        bump.append(normal(z) * .5 + .5)
    return tuple((np.clip(np.concatenate(a), 0, 1) * 255 + .5).astype(np.uint8) for a in (color, bump))


if __name__ == '__main__':
    import sys
    for a, n in zip(build(), ('color', 'normal')):
        Image.fromarray(a[::-1]).save(os.path.join(sys.argv[1], f'atlas_{n}.png'))
