"""不經過 Blender, 直接把 horse_sdf 的隱式曲面算成素色預覽圖, 並把 refs/horse.jpg 的輪廓疊上去比對。
用法: python preview_horse.py [body] [head]      輸出 renders/hp_body.jpg / hp_head.jpg"""
import sys, os, importlib
import numpy as np
from PIL import Image, ImageDraw
import horse_sdf as H

HERE = os.path.dirname(os.path.abspath(__file__))
F = np.float32
MM = 0.00332                      # 設定圖每像素的公尺數 (鬐甲高 1.42 m)


def view(c, right, up, w, h, depth, px):
    """正交相機 (球面追蹤): 中心 c, 畫面寬高 w/h (公尺), 沿視線取 depth, 像素大小 px; 回傳 (圖, 命中遮罩)"""
    right, up = np.array(right, dtype=F), np.array(up, dtype=F)
    fwd = np.cross(right, up)                       # 指向相機
    fwd = fwd if True else fwd
    us = np.arange(-w / 2, w / 2, px, dtype=F)
    vs = np.arange(h / 2, -h / 2, -px, dtype=F)
    V, U = np.meshgrid(vs, us, indexing='ij')
    t = np.zeros_like(U)
    live = np.ones(U.shape, dtype=bool)
    hit = np.zeros(U.shape, dtype=bool)
    for _ in range(70):
        if not live.any():
            break
        W = depth / 2 - t[live]
        P = [c[k] + U[live] * right[k] + V[live] * up[k] + W * fwd[k] for k in range(3)]
        d = H.horse(*P)
        h_ = d < 0.0006
        idx = np.where(live)
        hit[idx[0][h_], idx[1][h_]] = True
        t[idx[0][~h_], idx[1][~h_]] += np.maximum(d[~h_] * 0.8, 0.0005)
        out = (~h_) & (t[idx[0], idx[1]] > depth)
        live[idx[0][h_ | out], idx[1][h_ | out]] = False
    z = np.where(hit, -t, -depth)
    gy, gx = np.gradient(z, px)
    n = np.stack([-gx, gy, np.ones_like(z)], axis=-1)           # 相機空間法線 (x 右, y 上, z 朝相機)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    L1 = np.array([-0.45, 0.65, 0.62]); L1 /= np.linalg.norm(L1)
    L2 = np.array([0.7, 0.1, 0.4]); L2 /= np.linalg.norm(L2)
    sh = 0.16 + 0.70 * np.clip(n @ L1, 0, 1) + 0.22 * np.clip(n @ L2, 0, 1)
    sh = sh * (0.55 + 0.45 * n[..., 2] ** 0.5)
    img = np.where(hit, np.clip(sh, 0, 1) * 255, 205).astype(np.uint8)
    return Image.fromarray(img).convert('RGB'), hit


def ref_edge(box):
    """設定圖裁一塊, 回傳 (裁圖, 輪廓遮罩)"""
    im = Image.open(os.path.join(HERE, 'refs', 'horse.jpg')).convert('RGB').crop(box)
    a = np.asarray(im).astype(int)
    fg = (a.min(axis=2) < 205)
    e = np.zeros_like(fg)
    e[1:-1, 1:-1] = fg[1:-1, 1:-1] & ~(fg[:-2, 1:-1] & fg[2:, 1:-1] & fg[1:-1, :-2] & fg[1:-1, 2:])
    return im, e


def overlay(img, edge, col=(255, 40, 40)):
    img = img.resize((edge.shape[1], edge.shape[0]), Image.LANCZOS)
    a = np.asarray(img).copy()
    a[edge] = col
    return Image.fromarray(a)


def row(ims, hgt):
    ims = [im.resize((int(im.width * hgt / im.height), hgt), Image.LANCZOS) for im in ims]
    s = Image.new('RGB', (sum(i.width for i in ims), hgt), (40, 40, 40))
    x = 0
    for im in ims:
        s.paste(im, (x, 0)); x += im.width
    return s


what = sys.argv[1:] or ['body', 'head']
os.makedirs(os.path.join(HERE, 'renders'), exist_ok=True)
if 'body' in what:
    # 側視 (左側): 設定圖 x 330..1010, y 100..690  <->  Y = (x-640)*MM - 0.30, Z = (668-y)*MM
    box = (330, 100, 1010, 690)
    cy, cz = ((box[0] + box[2]) / 2 - 640) * MM - 0.30, (668 - (box[1] + box[3]) / 2) * MM
    side, _ = view((0, cy, cz), (0, 1, 0), (0, 0, 1), (box[2] - box[0]) * MM, (box[3] - box[1]) * MM, 0.9, 0.004)
    rim, e = ref_edge(box)
    fb = (60, 100, 290, 690)                                                # 正視: 中心 x=175
    front, _ = view((0, 0, (668 - 395) * MM), (1, 0, 0), (0, 0, 1), 230 * MM, 590 * MM, 2.6, 0.004)
    rf, ef = ref_edge(fb)
    bb = (1055, 100, 1285, 690)                                             # 後視: 中心 x=1170
    back, _ = view((0, 0, (668 - 395) * MM), (-1, 0, 0), (0, 0, 1), 230 * MM, 590 * MM, 2.6, 0.004)
    rb, eb = ref_edge(bb)
    q, _ = view((0, -0.25, 0.95), (0.80, -0.60, 0), (0, 0, 1), 2.2, 2.0, 2.8, 0.005)
    row([overlay(side, e), rim, overlay(front, ef), overlay(back, eb), q], 620).save(os.path.join(HERE, 'renders', 'hp_body.jpg'), quality=90)
if 'head' in what:
    c = (0, -1.10, 1.47)
    box = (330, 110, 520, 330)                                              # 設定圖的頭
    cy, cz = ((box[0] + box[2]) / 2 - 640) * MM - 0.30, (668 - (box[1] + box[3]) / 2) * MM
    side, _ = view((0, cy, cz), (0, 1, 0), (0, 0, 1), (box[2] - box[0]) * MM, (box[3] - box[1]) * MM, 0.5, 0.002)
    rim, e = ref_edge(box)
    e2 = np.asarray(Image.fromarray(e).resize((side.width, side.height), Image.NEAREST))
    front, _ = view((0, -1.0, 1.47), (1, 0, 0), (0, 0, 1), 0.40, 0.74, 1.0, 0.002)
    q, _ = view(c, (0.75, -0.66, 0), (0, 0, 1), 0.62, 0.74, 1.0, 0.002)
    q2, _ = view(c, (0.30, -0.954, 0), (0, 0, 1), 0.50, 0.74, 1.0, 0.002)
    row([overlay(side, e2), rim, q, q2, front], 640).save(os.path.join(HERE, 'renders', 'hp_head.jpg'), quality=90)
print('ok')
