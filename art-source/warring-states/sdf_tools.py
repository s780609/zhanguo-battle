"""隱式曲面 (SDF) 雕塑工具: 基本形狀、平滑聯集、雜訊、marching cubes。需要 numpy / scipy / scikit-image。"""
import numpy as np
from scipy.ndimage import map_coordinates, maximum_filter, minimum_filter
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from skimage.measure import marching_cubes

F = np.float32


def L(*a):
    return np.sqrt(sum(x * x for x in a))


def sph(X, Y, Z, c, r):
    return L(X - c[0], Y - c[1], Z - c[2]) - r


def ell(X, Y, Z, c, r):
    qx, qy, qz = (X - c[0]) / r[0], (Y - c[1]) / r[1], (Z - c[2]) / r[2]
    k0 = L(qx, qy, qz)
    k1 = L(qx / r[0], qy / r[1], qz / r[2])
    return k0 * (k0 - 1.0) / np.maximum(k1, 1e-6)


def cap(X, Y, Z, a, b, ra, rb=None):
    """膠囊 / 圓錐台 (半徑由 ra 線性變到 rb)"""
    rb = ra if rb is None else rb
    dx, dy, dz = b[0] - a[0], b[1] - a[1], b[2] - a[2]
    px, py, pz = X - a[0], Y - a[1], Z - a[2]
    h = np.clip((px * dx + py * dy + pz * dz) / (dx * dx + dy * dy + dz * dz), 0, 1)
    return L(px - dx * h, py - dy * h, pz - dz * h) - (ra + (rb - ra) * h)


def poly(X, Y, Z, pts):
    """折線管: pts = [(x, y, z, r), ...]"""
    d = None
    for a, b in zip(pts, pts[1:]):
        c = cap(X, Y, Z, a[:3], b[:3], a[3], b[3])
        d = c if d is None else np.minimum(d, c)
    return d


def rbox(X, Y, Z, c, h, r):
    qx = np.abs(X - c[0]) - (h[0] - r)
    qy = np.abs(Y - c[1]) - (h[1] - r)
    qz = np.abs(Z - c[2]) - (h[2] - r)
    return (L(np.maximum(qx, 0), np.maximum(qy, 0), np.maximum(qz, 0))
            + np.minimum(np.maximum(qx, np.maximum(qy, qz)), 0) - r)


def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def gauss(d, s):
    return np.exp(-(d / s) ** 2)


def sstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


_lat = np.random.default_rng(5).random((48, 48, 48)).astype(F)


def noise(X, Y, Z, sx, sy, sz, seed=0.0):
    """值雜訊 (-0.5..0.5); sx/sy/sz = 每公尺格數, 不等向可做出條紋"""
    c = np.stack([(X * sx + seed) % 48, (Y * sy + seed * 1.7) % 48, (Z * sz + seed * 2.3) % 48])
    return map_coordinates(_lat, c, order=1, mode='grid-wrap').astype(F) - F(0.5)


def fbm(X, Y, Z, s, oct=3, seed=0.0):
    n, a = 0, 1.0
    for o in range(oct):
        n = n + a * noise(X, Y, Z, s * 2 ** o, s * 2 ** o, s * 2 ** o, seed + 7.3 * o)
        a *= 0.5
    return n


def mesh(f, lo, hi, vox, chunk=3_000_000, close=0):
    """在 [lo, hi] 的格子上取 f=0 的等值面; 回傳 (verts, faces)。close = 先把窄於 2*close 格的縫和小洞填起來"""
    xs = np.arange(lo[0], hi[0] + vox, vox, dtype=F)
    ys = np.arange(lo[1], hi[1] + vox, vox, dtype=F)
    zs = np.arange(lo[2], hi[2] + vox, vox, dtype=F)
    step = max(1, chunk // (len(ys) * len(zs)))
    vol = np.empty((len(xs), len(ys), len(zs)), dtype=F)
    for i in range(0, len(xs), step):
        X, Y, Z = np.meshgrid(xs[i:i + step], ys, zs, indexing='ij')
        vol[i:i + step] = f(X, Y, Z)
    if close:
        ball = np.linalg.norm(np.indices((2 * close + 1,) * 3) - close, axis=0) <= close + 0.3
        vol = maximum_filter(minimum_filter(vol, footprint=ball), footprint=ball)
    v, fa, _, _ = marching_cubes(vol, 0.0, spacing=(vox, vox, vox))
    return (v + np.array(lo, dtype=F)).astype(F), fa.astype(np.int32)


def piece_of(v, f):
    """每個面屬於哪一塊 (用頂點相連判斷)"""
    g = coo_matrix((np.ones(len(f) * 2), (np.r_[f[:, 0], f[:, 1]], np.r_[f[:, 1], f[:, 2]])), shape=(len(v),) * 2)
    return connected_components(g, directed=False)[1][f[:, 0]]


def drop_specks(v, f, share=0.01):
    """丟掉面數不到 share 的碎屑"""
    k = piece_of(v, f)
    used, inv = np.unique(f[np.bincount(k)[k] > len(f) * share], return_inverse=True)
    return v[used], inv.reshape(-1, 3).astype(np.int32)


def tunnels(f):
    """一塊封閉網格有幾個貫穿的洞 (歐拉數 = 2 - 2 * 洞)"""
    e = np.unique(np.sort(np.r_[f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]], axis=1), axis=0)
    return (2 - (len(np.unique(f)) - len(e) + len(f))) // 2
