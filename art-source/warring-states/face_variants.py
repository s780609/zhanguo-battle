"""八種臉的參數、臉部貼圖上的加工 (膚色、皺紋、鬚根、疤) 和一根根的鬍鬚。由 build_organic.py 使用。

人像只有三張 (faces_src/faces.png), 長相接近; 要讓人一眼認得出是不同的人, 靠的是:
  1. 頭型: 臉長、顴骨、下顎寬、胖瘦、鼻、唇、眼形都拉開 (顱頂不變, 冑和髮髻才能共用)
  2. 貼圖: 兩張人像對齊後混合或左右翻面, 再換膚色、加皺紋、鬚根
  3. 鬍鬚: 薄薄一層底, 上面長幾千根帶彎的毛束
"""
import numpy as np
from sdf_tools import *

# 眉: (x, y, z, 粗) 由內而外四點
def brow(z=0.0, slant=0.0, arch=0.0):
    """slant > 0 = 眉梢上揚, arch > 0 = 中段拱起 (公尺)"""
    return [(0.009, -0.085, 0.0140 + z - slant * 0.4, 0.0030), (0.022, -0.086, 0.0190 + z + arch * 0.6, 0.0036),
            (0.036, -0.082, 0.0205 + z + arch + slant * 0.4, 0.0030), (0.050, -0.072, 0.0160 + z + slant, 0.0012)]


def eyes(open_, w=0.0125, tilt=6.0, **k):
    """open_ = 眼裂半高, w = 半寬 -> 兩球交集的參數"""
    a = (w * w - open_ * open_) / (2 * open_)
    return dict(eye_a=a, eye_R=a + open_, eye_tilt=tilt, **k)


#   photo = [(人像, 比重, 左右翻面)]; tone = 膚色倍率 (r, g, b), lum = 皮膚亮度; mus / goat / beard / long = 鬍鬚的量
_0 = dict(mus=0, goat=0, tuft=0, beard=0, long=0, stubble=0, crease=0.5)
FACES = {
    # 年輕、鵝蛋臉、厚唇、沒有鬍鬚
    'a': dict(_0, photo=[('a', 1, 0)], mid_w=0.97, jaw_w=0.84, jaw_r=0.80, chin_w=0.86, chin_z=0.006, brow=0.85, nose_w=0.90, lip_t=1.30, mouth_w=1.00,
              age=0.2, hollow=0.3, tone=(1.0, 1.0, 1.0), lum=0.265, **eyes(0.0042, 0.0126, 7)),
    # 清瘦、顴骨高、左頰一道疤、八字短髭
    'b': dict(_0, photo=[('b', 1, 0)], face_l=1.045, mid_w=0.92, jaw_w=0.84, jaw_r=0.85, chin_w=0.84, chin_z=-0.002, cheek=1.10, brow=0.98, nose_w=0.90, nose_proj=0.003,
              lip_t=0.92, mouth_w=1.02, age=1.1, hollow=2.1, mus=0.85, scar=1, tone=(0.99, 0.98, 0.95), lum=0.225, brows=brow(-0.001, 0.0015), **eyes(0.0034, 0.0124, 8)),
    # 國字臉、寬下巴、闊嘴、滿臉鬍渣
    'c': dict(_0, photo=[('c', 1, 0)], face_l=0.985, mid_w=1.05, jaw_w=1.10, jaw_r=1.16, chin_w=1.42, chin_z=0.004, brow=1.08, cheek=1.02, nose_w=1.12, nose_t=1.12, lip_t=1.05,
              mouth_w=1.18, age=1.0, hollow=0.4, stub=0.9, brow_k=1.25, brows=brow(-0.002, -0.001), tone=(1.0, 0.95, 0.88), lum=0.205, **eyes(0.0034, 0.0126, 4)),
    # 圓臉壯漢: 肉頰、蒜頭鼻、小眼、絡腮鬍, 臉色紅
    'd': dict(_0, photo=[('c', 0.55, 1), ('a', 0.45, 0)], face_l=0.965, mid_w=1.08, jaw_w=1.14, jaw_r=1.10, chin_w=1.10, chin_z=0.010, fat=0.98, brow=1.05, cheek=1.10, nose_w=1.24, nose_t=1.28,
              nose_len=0.002, lip_t=1.25, mouth_w=0.98, age=0.7, hollow=0.0, beard=1, mus=1.1, brow_k=1.45, brows=brow(0.001, -0.001), tone=(1.10, 0.92, 0.84), lum=0.225,
              **eyes(0.0031, 0.0114, 3)),
    # 老兵: 長臉、頰凹、眼角下垂、皺紋深, 花白的垂髭和山羊鬍
    'e': dict(_0, photo=[('b', 0.6, 1), ('c', 0.4, 0)], face_l=1.075, mid_w=0.95, jaw_w=0.90, jaw_r=0.95, chin_w=0.95, chin_z=0.000, brow=1.05, cheek=1.05, nose_w=1.05, nose_t=1.10, nose_len=-0.003,
              nose_proj=0.002, lip_t=0.72, mouth_w=1.08, age=2.0, hollow=1.5, mus=1.0, droop=1, goat=1.0, grey=1, wrinkle=1, brow_k=1.1, brows=brow(-0.001, -0.004, 0.001), tone=(0.97, 0.95, 0.90), lum=0.190,
              **eyes(0.0031, 0.0122, 0)),
    # 少年兵: 短圓臉、大眼、細眉、小鼻, 白淨
    'f': dict(_0, photo=[('a', 1, 1)], face_l=0.925, mid_w=1.05, jaw_w=0.90, jaw_r=0.72, chin_w=0.80, chin_z=0.010, fat=0.80, brow=0.72, cheek=0.92, nose_w=0.86, nose_t=0.92, nose_len=0.004,
              nose_proj=-0.003, lip_t=1.15, mouth_w=0.90, age=0.0, hollow=0.0, eye_dx=0.0012, brow_k=0.70, brows=brow(0.003, 0.000, 0.001), tone=(1.03, 1.02, 1.02), lum=0.325, **eyes(0.0050, 0.0126, 5)),
    # 北地漢子: 寬顴、細長吊眼、塌鼻, 曬得黑紅, 兩撇細髭
    'g': dict(_0, photo=[('c', 0.5, 0), ('a', 0.5, 1)], face_l=1.00, mid_w=1.06, jaw_w=1.00, jaw_r=1.00, chin_w=0.92, chin_z=0.004, cheek=1.12, brow=0.90, nose_w=1.14, nose_proj=-0.005, nose_t=0.98,
              lip_t=0.95, mouth_w=1.10, age=0.9, hollow=0.9, mus=0.62, tuft=1, brow_k=0.80, brows=brow(0.002, 0.003), tone=(1.08, 0.90, 0.80), lum=0.165, **eyes(0.0026, 0.0136, 12)),
    # 主將: 長方臉、高鼻、劍眉鳳眼、及胸的長髯
    'h': dict(_0, photo=[('b', 0.65, 1), ('a', 0.35, 1)], face_l=1.05, mid_w=1.00, jaw_w=1.04, jaw_r=1.15, chin_w=1.12, chin_z=0.000, brow=1.04, cheek=1.04, nose_w=0.94, nose_proj=0.005, nose_len=-0.002,
              lip_t=1.0, mouth_w=1.05, age=1.0, hollow=0.8, mus=1.1, droop=0.7, beard=0.85, long=1, brow_k=1.35, brows=brow(0.000, 0.005), tone=(1.05, 0.94, 0.86), lum=0.215, **eyes(0.0034, 0.0132, 11)),
}


def paint(img, gx, gz, fp, scar):
    """在對齊頭模的臉部貼圖 (線性色) 上加工。gx, gz = 頭部局部座標 (已除掉臉的長寬縮放)"""
    ax = np.abs(gx)
    nl, mw = fp('nose_len', 0), fp('mouth_w')
    rng = np.random.default_rng(7)

    def seg(pts, w, x=ax):
        """到折線的距離 -> 高斯"""
        d = np.full(gx.shape, 9.0)
        for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
            dx, dz = x1 - x0, z1 - z0
            t = np.clip(((x - x0) * dx + (gz - z0) * dz) / (dx * dx + dz * dz), 0, 1)
            d = np.minimum(d, np.hypot(x - x0 - t * dx, gz - z0 - t * dz))
        return np.exp(-(d / w) ** 2)

    def dark(m, k, tint=(0.62, 0.45, 0.38)):
        m = np.clip(m * k, 0, 1)[..., None]
        img[:] = img * (1 - m) + img * np.array(tint) * m

    age = fp('age')
    dark(seg([(0.0175, -0.045 + nl), (0.0235, -0.056), (0.0285 * mw, -0.072)], 0.0018), min(0.75, 0.34 * age))        # 法令紋
    dark(seg([(0.016, -0.011), (0.027, -0.0165), (0.039, -0.014)], 0.0016), min(0.70, 0.30 * age))                  # 眼袋
    dark(seg([(0.047, 0.001), (0.060, 0.006)], 0.0008) + seg([(0.047, -0.003), (0.061, -0.004)], 0.0008) + seg([(0.046, -0.006), (0.058, -0.013)], 0.0008), min(0.75, 0.32 * age))
    dark(np.exp(-(((ax - 0.046) / 0.012) ** 2 + ((gz + 0.058) / 0.018) ** 2)), 0.20 * min(fp('hollow'), 2.2))        # 頰凹
    if fp('wrinkle', 0):
        for k, z in enumerate((0.034, 0.0415, 0.049)):                                                                # 抬頭紋
            wob = 0.0012 * np.sin(gx * 130 + k * 2.1)
            dark(np.exp(-((gz - z - wob + 2.2 * gx * gx) / 0.0016) ** 2) * (1 - sstep(0.018, 0.044, ax)) * (0.75 + 0.25 * np.sin(gx * 260 + k)), 0.55)
        dark(seg([(0.0048, 0.012), (0.0062, 0.028)], 0.0017), 0.42)                                                    # 川字紋
        dark(seg([(0.0285 * mw, -0.074), (0.0300 * mw, -0.090)], 0.0012), 0.6)                                        # 嘴角往下
        dark(seg([(0.034, -0.024), (0.045, -0.042)], 0.0010) + seg([(0.040, -0.022), (0.050, -0.038)], 0.0009), 0.45)   # 頰紋
    # 鬚根: 鬍鬚底下和鬍渣都是皮膚上一點一點的深色, 邊緣稀疏
    low = np.maximum(sstep(-0.050, -0.074, gz + 0.30 * np.maximum(0, 0.052 - ax) - 0.004), sstep(0.040, 0.054, ax) * sstep(0.004, -0.020, gz))
    lipz = -0.0708
    lip = 1 - sstep(0.80, 1.15, np.hypot(gx / (0.0245 * mw), (gz - lipz) / (0.0090 * max(fp('lip_t'), 0.9))))
    mus = np.exp(-(((ax - 0.012) / 0.020) ** 2 + ((gz + 0.0575) / 0.0062) ** 2) ** 1.6)
    chin = np.exp(-((ax / 0.022) ** 2 + ((gz + 0.103) / 0.020) ** 2) ** 1.5)
    root = np.maximum(np.maximum(np.maximum(low, mus) * max(fp('stub', 0), 1.0 if fp('beard') else 0), mus * min(1, fp('mus') * 1.1)), chin * min(1, fp('goat') + 0.4 * fp('tuft')))
    root = root * (1 - lip)
    if root.max() > 0:
        from scipy.ndimage import gaussian_filter
        sp = gaussian_filter(rng.random(gx.shape), 1.1)
        sp = np.clip((sp - sp.mean()) / sp.std() * 0.38 + 0.52, 0, 1)
        m = np.clip(root * ((0.72 + 0.35 * sp) if fp('beard') else (0.30 + 0.40 * sp)), 0, 0.95)[..., None]
        hc = np.array((0.060, 0.055, 0.052) if fp('grey', 0) else (0.026, 0.021, 0.019))
        img[:] = img * (1 - m) + hc * m
    if fp('scar', 0):
        (x0, _, z0), (x1, _, z1) = scar
        s = seg([(x0, z0), (x1, z1)], 0.0022, gx)[..., None] * 0.55
        img[:] = img * (1 - s) + np.array((0.33, 0.15, 0.115)) * s
        s = seg([(x0, z0), (x1, z1)], 0.0009, gx)[..., None] * 0.75
        img[:] = img * (1 - s) + np.array((0.47, 0.30, 0.24)) * s
    return img


# ----------------------------------------------------------------------------
# 鬍鬚的毛束
# ----------------------------------------------------------------------------
def strands(v, f, fp, seed=3):
    """從頭模表面長出毛束。v = 頭部局部座標 (真實尺寸)。回傳 v, f, uv(橫向 0-1, 沿長度 0-1)"""
    fl = fp('face_l')
    mw, cz = fp('mouth_w'), fp('chin_z', 0)
    rng = np.random.default_rng(seed)
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
    n = np.cross(b - a, c - a).astype(np.float64)
    area = np.linalg.norm(n, axis=1) / 2
    n /= np.maximum(2 * area, 1e-14)[:, None]
    if (n[:, 1] * ((a + b + c)[:, 1] / 3 - 0.008) * area).sum() < 0:
        n = -n
    m = (a + b + c) / 3
    X, Y, Z = m[:, 0], m[:, 1], np.where(m[:, 2] < 0, m[:, 2] / fl, m[:, 2])
    AX = np.abs(X)
    lip = np.hypot(X / (0.0250 * mw), (Z + 0.0708 + 3 * X * X) / 0.0105) < 1.0
    neck = (Z < -0.106 - 0.45 * np.maximum(0, -Y - 0.034)) | ((AX > 0.067) & (Y > -0.016))
    zones = []                                         # (權重, 根數, 種類)
    if fp('mus'):
        w = np.exp(-(((AX - 0.013) / 0.0165) ** 2 + ((Z + 0.0585 + 0.22 * np.maximum(0, AX - 0.010)) / 0.0042) ** 2) ** 2) * (Y < -0.070) * (AX > 0.0016) * (Z < -0.0525)
        zones.append((w * ~lip, int(900 * fp('mus')), 'mus'))
    if fp('goat') or fp('tuft'):
        g = max(fp('goat'), 0.55 * fp('tuft'))
        w = np.exp(-((AX / (0.019 * g)) ** 2 + ((Z + 0.104 - cz) / 0.014) ** 2) ** 2) + 0.8 * np.exp(-((AX / 0.0055) ** 2 + ((Z + 0.0865) / 0.0035) ** 2) ** 2)
        zones.append((w * ~lip * (Y < -0.045), int(1300 * g), 'goat'))
    if fp('beard'):
        edge = -0.052 + 0.95 * np.maximum(0, AX - 0.030)                       # 鬚的上緣: 嘴角往鬢角斜上去
        w = sstep(edge + 0.003, edge - 0.006, Z) * (Y < 0.000) * (Z > -0.135) * (Z < 0.004) * ~neck
        w = w * (1 - 0.85 * ((AX < 0.026) & (Z > -0.078))) * (1 + 1.4 * (Z > -0.070)) * (1 + 0.9 * sstep(0.030, 0.046, AX)) * (1 + (1.6 if fp('long') else 0) * ((Z < -0.088) & (AX < 0.034)))
        zones.append((w * ~lip, int((7600 if fp('long') else 7000) * fp('beard')), 'beard'))
    V, F, UV = [], [], []
    base = 0
    for w, count, kind in zones:
        pr = area * np.maximum(w, 0)
        if pr.sum() <= 0:
            continue
        t = rng.choice(len(f), count, p=pr / pr.sum())
        r1, r2 = np.sqrt(rng.random(count)), rng.random(count)
        p = (1 - r1)[:, None] * a[t] + (r1 * (1 - r2))[:, None] * b[t] + (r1 * r2)[:, None] * c[t]
        N = n[t]
        x, z = p[:, 0], np.where(p[:, 2] < 0, p[:, 2] / fl, p[:, 2])
        sx = np.tanh(x / 0.004)
        one = np.ones(count)
        if kind == 'mus':
            out = np.stack([sx * 0.95, -0.10 * one, -(0.42 + 14 * np.abs(x)) * one], 1)
            ln = 0.010 + 0.30 * np.abs(x) + (0.022 * fp('droop', 0)) * sstep(0.012, 0.026, np.abs(x))
            lift, grav, wid = 0.22, 0.55 + 0.9 * fp('droop', 0), 0.00080
        elif kind == 'goat':
            out = np.stack([-x * 6, -0.25 * one, -one], 1)
            ln = 0.013 + 0.026 * fp('goat') * sstep(-0.086, -0.108, z)
            lift, grav, wid = 0.35, 0.45, 0.00085
        else:
            side = sstep(0.030, 0.056, np.abs(x))
            out = np.stack([sx * 0.10, -0.30 * (1 - side), -one], 1)
            ln = 0.0085 + 0.0110 * sstep(-0.070, -0.105, z)
            if fp('long'):
                ln = ln * 0.9 + 0.066 * fp('long') * sstep(-0.086, -0.112, z) * (1 - sstep(0.018, 0.044, np.abs(x)))
            lift, grav, wid = 0.42 - 0.24 * side, 0.45 + 0.8 * fp('long'), 0.00095
        ln = ln * (0.70 + 0.55 * rng.random(count))
        d = out - (out * N).sum(1)[:, None] * N                                 # 貼著皮膚走, 再抬起一點
        d /= np.maximum(np.linalg.norm(d, axis=1), 1e-9)[:, None]
        d = d + N * (np.asarray(lift) * (0.6 + 0.8 * rng.random(count)))[:, None] + rng.normal(0, 0.13, (count, 3))
        d /= np.linalg.norm(d, axis=1)[:, None]
        seg = 6 if fp('long') and kind == 'beard' else 4
        pts = [p - N * 0.0006]
        for k in range(seg):
            d = d + np.array([0, 0, -1.0]) * grav / seg + rng.normal(0, 0.05, (count, 3))
            d /= np.linalg.norm(d, axis=1)[:, None]
            pts.append(pts[-1] + d * (ln / seg)[:, None])
        P = np.stack(pts, 1)                                                    # (count, seg+1, 3)
        k = max(24, count // 26)                                                # 一撮一撮: 毛尖往同一撮的中心靠
        ci = rng.choice(count, k, replace=False)
        own = np.argmin(((p[:, None] - p[ci][None]) ** 2).sum(2), 1)
        for j in range(1, seg + 1):
            s = 0.62 * (j / seg) ** 1.3
            P[:, j] = P[:, j] * (1 - s) + (P[ci[own], j] + (p - p[ci[own]]) * 0.35) * s
        T = np.gradient(P, axis=1)
        Nn = N[:, None] * 1.0 + np.array([0, -0.4, 0.0])
        side = np.cross(T, Nn)
        side /= np.maximum(np.linalg.norm(side, axis=2), 1e-9)[..., None]
        tt = np.linspace(0, 1, seg + 1)
        hw = wid * (0.75 + 0.5 * rng.random(count))[:, None] * np.interp(tt, [0, 0.25, 0.7, 1], [0.75, 1.0, 0.75, 0.10])[None]
        A, B = P - side * hw[..., None] / 2, P + side * hw[..., None] / 2
        vv = np.stack([A, B], 2).reshape(-1, 3)                                 # 每根 (seg+1)*2 點
        uv = np.stack([np.tile([0.0, 1.0], (count * (seg + 1))), np.tile(np.repeat(tt, 2), count)], 1)
        i = (np.arange(count) * (seg + 1) * 2)[:, None] + (np.arange(seg) * 2)[None]
        i = i.ravel() + base
        q = np.concatenate([np.stack([i, i + 1, i + 3], 1), np.stack([i, i + 3, i + 2], 1)])
        fn = np.cross(vv[q[:, 1] - base] - vv[q[:, 0] - base], vv[q[:, 2] - base] - vv[q[:, 0] - base])
        own_n = N[(q[:, 0] - base) // ((seg + 1) * 2)] + np.array([0, -0.4, 0])
        bad = (fn * own_n).sum(1) < 0
        q[bad] = q[bad][:, ::-1]
        V.append(vv); F.append(q); UV.append(uv)
        base += len(vv)
    if not V:
        return None
    return np.concatenate(V).astype(np.float32), np.concatenate(F).astype(np.int32), np.concatenate(UV).astype(np.float32)
