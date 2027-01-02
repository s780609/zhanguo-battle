"""把算好的景畫成絹上的青綠設色：勾墨線、收斂顏色、遠處淡入雲氣，背景是水墨遠山。也畫還沒蓋時用的白描。"""
import numpy as np
from scipy import ndimage as nd


def load(path):
    import OpenImageIO as oiio
    f, parts, names, at = oiio.ImageInput.open(path), [], {}, 0
    while f.seek_subimage(at, 0):                            # Blender 一種資料存一層
        spec = f.spec()
        parts.append(f.read_image(at, 0, 0, spec.nchannels, 'float').reshape(spec.height, spec.width, spec.nchannels))
        for n in spec.channelnames:
            names[n.split('.', 1)[1]] = len(names)
        at += 1
    f.close()
    return np.concatenate(parts, -1), names


def noise(h, w, cell, seed, octaves=5):
    """0 到 1 的雲狀雜訊，cell 是最大的一塊多寬（像素）。"""
    r = np.random.default_rng(seed)
    out, k, total = np.zeros((h, w)), 1.0, 0.0
    for o in range(octaves):
        c = max(cell / 2 ** o, 1.0)
        g = r.random((int(h / c) + 4, int(w / c) + 4))
        y, x = np.mgrid[0:h, 0:w] / c + 1
        out += k * nd.map_coordinates(g, [y, x], order=3, mode='nearest')
        total += k
        k *= .5
    return np.clip(out / total, 0, 1)


def step(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def hexed(h):
    return np.array([(h >> k & 255) / 255 for k in (16, 8, 0)])


def silk(h, w, seed, tone=0xe3cf9f):
    """舊絹：經緯的細紋、深淺不勻。"""
    y, x = np.mgrid[0:h, 0:w]
    weave = .5 + .25 * np.sin(x * 2.2) + .25 * np.sin(y * 2.0)
    cloud, fine = noise(h, w, w / 2.5, seed), noise(h, w, 5, seed + 1, 3)
    return hexed(tone) * (.90 + .20 * cloud + .05 * (weave - .5) + .07 * (fine - .5))[..., None]


def hills(h, w, seed, line):
    """水墨遠山，三重，越遠越淡。line 是地平線在畫面上的高度（0 到 1，從上往下）。回傳每重的墨色深淺。"""
    r = np.random.default_rng(seed)
    x = np.arange(w) / w
    y = np.arange(h)[:, None] / h
    out = np.zeros((h, w, 3)); cover = np.zeros((h, w))
    for k, (up, dark, hue) in enumerate(((.30, .30, 0x8fa39a), (.21, .46, 0x5f8a7c), (.12, .62, 0x3f6f62))):
        peak = np.zeros(w)
        for _ in range(5 + 2 * k):
            c, s, a = r.uniform(-.1, 1.1), r.uniform(.07, .20), r.uniform(.35, 1)
            peak = np.maximum(peak, a * np.exp(-np.abs((x - c) / s) ** 1.45))
        jag = noise(1, w, w / 9, seed + 7 * k + 3, 6)[0] - .5
        top = line - up * (peak * .9 + .1) - .05 * jag
        inside = step(0, .006, y - top)
        down = np.clip((y - top) / (up * .9), 0, 1)
        fold = noise(h, w, w / 14, seed + 31 * k, 5)
        ink = dark * (1 - down) ** .8 * (.55 + .9 * fold)      # 山頂濃，往下化開成雲氣
        a = np.clip(inside * ink * 1.35, 0, 1)
        out = mix(out, np.broadcast_to(hexed(hue), out.shape), a)
        cover = cover + (1 - cover) * a
    return out / np.maximum(cover, 1e-4)[..., None], cover


def smooth(c, k=3, rounds=2):
    """保邊的平滑（Kuwahara）：小碎點收成一塊一塊的顏色，像筆染的。"""
    for _ in range(rounds):
        lum = c @ (.3, .59, .11)
        best, out = np.full(lum.shape, 9e9), c.copy()
        s = 2 * k - 1
        m = np.stack([nd.uniform_filter(c[..., i], s) for i in range(3)], -1)
        v = nd.uniform_filter(lum * lum, s) - nd.uniform_filter(lum, s) ** 2
        for dy in (-k + 1, k - 1):
            for dx in (-k + 1, k - 1):
                mm, vv = np.roll(m, (dy, dx), (0, 1)), np.roll(v, (dy, dx), (0, 1))
                t = vv < best
                best = np.where(t, vv, best); out = np.where(t[..., None], mm, out)
        c = out
    return c


def edges(px, name):
    """哪裡該勾線、勾多重：輪廓、轉折、不同的東西交界。"""
    z = px[..., name['Depth.Z']].astype(np.float64)
    n = np.stack([px[..., name['Normal.' + a]] for a in 'XYZ'], -1)
    a = px[..., name['Combined.A']]
    z = np.where(a > .5, z, 1e4); z = np.minimum(z, 1e4)
    q = 1 / np.maximum(z, 1e-3)
    bend = np.abs(nd.convolve(q, [[0, 1, 0], [1, -4, 1], [0, 1, 0]])) / q      # 遠近突然跳開；平面斜著退遠不算
    outer = step(.010, .05, bend)
    turn = sum(np.abs(nd.sobel(n[..., i], 0)) + np.abs(nd.sobel(n[..., i], 1)) for i in range(3)) / 8
    inner = step(.22, .9, turn)
    return outer, inner, z, n, a


def plume(c, x, y, k, seed):
    """一縷煙，從 (x, y) 往右上飄，邊飄邊散。"""
    h, w = c.shape[:2]
    v, u = np.mgrid[0:h, 0:w] / np.array([h, w])[:, None, None]
    up = (y - v) / max(k, .2)                                # 離爐頂多高
    puff = noise(h, w, w / 9, seed + int(x * 97), 5)
    mid = x + k * (.10 * up + .55 * np.maximum(up, 0) ** 1.6) + .05 * k * np.sin(up * 9 + x * 20) + (puff - .5) * .10 * k
    wide = k * (.05 + .26 * np.maximum(up, 0))
    t = np.exp(-((u - mid) / wide) ** 2) * step(-.02, .06, up) * (1 - step(.45, 1.15, up)) * (.35 + .9 * puff)
    return mix(c, np.broadcast_to(hexed(0xefe6d0), c.shape) * (.72 + .3 * puff)[..., None], np.clip(t * .85, 0, 1))


def picture(path, seed, line=.34, haze=(60, 260), sky=0xd6bd86, smoke=()):
    """回傳 (設色, 白描)，都是 H×W×3，sRGB，0 到 1。"""
    px, name = load(path)
    h, w = px.shape[:2]
    rgb = np.stack([px[..., name['Combined.' + c]] for c in 'RGB'], -1).astype(np.float64)
    outer, inner, z, n, a = edges(px, name)
    rgb = np.where(rgb <= .0031308, rgb * 12.92, 1.055 * np.maximum(rgb, 1e-6) ** (1 / 2.4) - .055)
    rgb = 1 - np.exp(-np.maximum(rgb, 0) * 1.25)
    rgb = rgb / (1 - np.exp(-1.25))
    rgb = rgb + .07 * np.sin((np.clip(rgb, 0, 1) - .5) * 2 * np.pi) * (rgb < 1)     # 暗的再沉一點、亮的再提一點
    c = smooth(rgb, 3, 1) * .35 + rgb * .65
    # 礦物顏色：草往石綠靠，藍灰的瓦往石青靠，整體濃一點；紅的本來就夠了
    grey = (c @ (.3, .59, .11))[..., None]
    c = grey + (c - grey) * 1.2
    r, g, b = c[..., 0], c[..., 1], c[..., 2]
    green, blue = step(.01, .10, g - np.maximum(r, b)), step(-.01, .05, b - r)
    lum = np.clip(grey, 0, 1)
    c = mix(c, lum * hexed(0x5f8f62) * 1.45, green * .38)
    c = mix(c, lum * hexed(0x4f7f9c) * 1.6, blue * .38)
    base = silk(h, w, seed, sky)
    far, cover = hills(h, w, seed + 5, line)
    back = mix(base, base * far * 1.1, cover)
    grain = base / hexed(sky)
    c = np.clip(c, 0, 1.1) * .94 * (.80 + .20 * grain)
    fog = step(haze[0], haze[1], z)
    c = mix(c, base * .98, fog)
    c = mix(back, c, a * (1 - step(.45, 1, fog)))      # 地面遠遠化進雲氣裡，露出山腳
    for x, y, k in smoke:
        c = plume(c, x, y, k, seed)
    # 墨線：粗細、濃淡隨筆變化，遠的淡
    wob = noise(h, w, 40, seed + 9, 3)
    wide = nd.gaussian_filter(outer, .55) * 1.1
    near = np.clip(1 - fog * 1.6, 0, 1)
    ink = np.clip(wide * (.35 + .8 * wob) + inner * .30 * (.3 + wob), 0, 1) * near
    c = mix(c, np.broadcast_to(hexed(0x1e1610), c.shape), ink * .72)
    # 白描：只有線和一點淡墨的明暗
    shade = np.clip(1 - lum[..., 0] * 1.25, 0, 1)
    line_ink = np.clip(wide * (.6 + .6 * wob) + inner * .75, 0, 1) * near
    plain = silk(h, w, seed + 2, 0xcdb98c)
    plain = mix(plain, np.broadcast_to(hexed(0x54463a), plain.shape), a * shade * (1 - fog) * .42)
    plain = mix(plain, np.broadcast_to(hexed(0x2a1f18), plain.shape), line_ink * .85)
    # 四邊稍暗
    y, x = np.mgrid[0:h, 0:w]
    edge = np.minimum(np.minimum(x, w - 1 - x) / w, np.minimum(y, h - 1 - y) / h)
    dim = (.78 + .22 * step(0, .09, edge))[..., None]
    return np.clip(c * dim, 0, 1), np.clip(plain * dim, 0, 1)
