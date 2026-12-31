# =============================================================================
# 秦銳士的雙手長劍 (Ruishi_Sword)、遠看用的簡化版 (Ruishi_Sword_Far) 和配它的鞘 (Ruishi_Scabbard)
# 遊戲只有漫射光、一個三角形一個顏色, 所以劍刃、劍面、劍脊各是一條面, 用不同的材質分開, 遠近都看得出是劍。
# 形狀寫成純資料 (不用 bpy): 每一項是 (材質, 頂點 [(x 厚, y 寬, z 長)], 面 [頂點編號]), 由 build_bu_zu.py 放進零件;
# 底色也抄在遊戲的轉檔工具 tools/models/build_units.py 的 PAINT, 改顏色兩邊要一起改。
# 握點在原點, 劍尖在 z = 1.0, 護手不超過 z = 0.08: 和遊戲的待命姿勢 (Idle.cs 的 Great.Tip、Guard) 對好的, 不要改。
# =============================================================================
RS_COLOR = {                                       # 底色 (線性), 粗糙度, 金屬
    'rs_edge': ((0.500, 0.515, 0.535), 0.20, 1.0),      # 劍刃: 磨亮的冷白鋼
    'rs_steel': ((0.185, 0.200, 0.225), 0.32, 1.0),     # 劍面
    'rs_ridge': ((0.062, 0.070, 0.084), 0.40, 1.0),     # 劍脊
    'rs_far': ((0.330, 0.345, 0.370), 0.28, 1.0),       # 遠看: 劍刃和劍面併成一條的平均
    'rs_bronze': ((0.240, 0.152, 0.055), 0.36, 1.0),    # 劍格、劍首、鞘上的銅件
    'rs_cord': ((0.105, 0.013, 0.011), 0.80, 0.0),      # 劍柄纏的朱繩
    'rs_grip': ((0.030, 0.018, 0.014), 0.70, 0.0),      # 繩圈之間的黑革
    'rs_lacq': ((0.026, 0.019, 0.019), 0.34, 0.0),      # 鞘: 黑漆
}


def rs_faces(rings, mats):
    """一圈一圈的截面 (同樣點數, 繞 z 軸) 之間拉出面, 第 i 條用 mats[i]。最後一圈只有一個點就是尖端。每條各用各的頂點, 顏色才不會糊在一起"""
    out = []
    for a, b in zip(rings, rings[1:]):
        n = len(a) if len(a) > 1 else len(b)
        for i in range(n):
            j = (i + 1) % n
            q = [a[i], a[j]] if len(a) > 1 else [a[0]]
            q += [b[j], b[i]] if len(b) > 1 else [b[0]]
            out.append((mats[i], q, _rs_out(q)))
    return out


def _rs_out(q, away=None):
    """面朝外: 法線要離開 z 軸 (或朝 away)"""
    a, b, c = q[0], q[1], q[2]
    u, v = [b[k] - a[k] for k in range(3)], [c[k] - a[k] for k in range(3)]
    n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
    d = away or (sum(p[0] for p in q), sum(p[1] for p in q), 0)
    f = list(range(len(q)))
    return [f if sum(x * y for x, y in zip(n, d)) > 0 else f[::-1]]


def rs_cap(ring, mat, z):
    """把一圈封起來, z = 1 朝劍尖、-1 朝劍首"""
    return [(mat, list(ring), _rs_out(ring, (0, 0, z)))]


def rs_blade(z, w, h):
    """劍身的截面: 刃 - 面 - 脊 - 面 - 刃, 兩面各五條 (w 半寬, h 脊的半厚)"""
    side = [(0.0, w), (h * 0.52, w * 0.62), (h, w * 0.17), (h, -w * 0.17), (h * 0.52, -w * 0.62)]
    return [(x, y, z) for x, y in side] + [(-x, -y, z) for x, y in side]


def rs_oval(z, rx, ry, n, turn=0.5):
    import math
    return [(rx * math.cos(2 * math.pi * (k + turn) / n), ry * math.sin(2 * math.pi * (k + turn) / n), z) for k in range(n)]


def rs_hex(z, t, w):
    """鞘的截面: 扁六角"""
    return [(0, w, z), (t, w * 0.52, z), (t, -w * 0.52, z), (0, -w, z), (-t, -w * 0.52, z), (-t, w * 0.52, z)]


RS_BLADE = [(0.060, 0.0370, 0.0110), (0.560, 0.0300, 0.0096), (0.845, 0.0305, 0.0082)]      # 近護手寬 7.4 公分, 中段略收, 靠近劍尖再放寬
RS_TIP = 1.0


def rs_sword():
    cut = ['rs_edge', 'rs_steel', 'rs_ridge', 'rs_steel', 'rs_edge']
    out = rs_faces([rs_blade(*r) for r in RS_BLADE] + [[(0.0, 0.0, RS_TIP)]], cut * 2)                # 劍身 50 面
    # 劍格: 兩翼往劍尖翹的凹字形, 寬 14 公分, 中間厚、兩端薄
    edge = [(-0.070, 0.079, 0.009), (-0.034, 0.066, 0.017), (0.034, 0.066, 0.017), (0.070, 0.079, 0.009),
            (0.064, 0.052, 0.009), (0.024, 0.038, 0.017), (-0.024, 0.038, 0.017), (-0.064, 0.052, 0.009)]      # (寬, 長, 半厚)
    for s in (1, -1):
        f = [(s * t, y, z) for y, z, t in edge]
        for q in ((0, 1, 6, 7), (1, 2, 5, 6), (2, 3, 4, 5)):
            out.append(('rs_bronze', [f[i] for i in q], _rs_out([f[i] for i in q], (s, 0, 0))))
    for (y0, z0, t0), (y1, z1, t1) in zip(edge, edge[1:] + edge[:1]):
        q = [(t0, y0, z0), (t1, y1, z1), (-t1, y1, z1), (-t0, y0, z0)]
        out.append(('rs_bronze', q, _rs_out(q, (0, (y0 + y1) / 2, (z0 + z1) / 2 - 0.058))))
    # 劍柄: 朱繩和黑革一圈隔一圈, 繩圈鼓起來
    n, top, end = 9, 0.042, -0.222
    rings = [rs_oval(top + (end - top) * k / n, *((0.0125, 0.0150) if k % 2 else (0.0140, 0.0168)), 5) for k in range(n + 1)]
    for k in range(n):
        out += rs_faces(rings[k:k + 2], ['rs_grip' if k % 2 else 'rs_cord'] * 5)
    # 劍首: 銅圓盤
    a, b = rs_oval(-0.220, 0.026, 0.029, 8), rs_oval(-0.236, 0.029, 0.032, 8)
    out += rs_faces([a, b], ['rs_bronze'] * 8) + rs_cap(a, 'rs_bronze', 1)
    out += [('rs_bronze', [b[i], b[(i + 1) % 8], (0.0, 0.0, -0.244)], _rs_out([b[i], b[(i + 1) % 8], (0.0, 0.0, -0.244)], (0, 0, -1))) for i in range(8)]
    return out


def rs_sword_far():
    """16 公尺外用: 輪廓和近看一樣, 刃和面併成一條, 脊留著"""
    def cut(z, w, h):
        return [(0.0, w, z), (h, w * 0.20, z), (h, -w * 0.20, z), (0.0, -w, z), (-h, -w * 0.20, z), (-h, w * 0.20, z)]
    out = rs_faces([cut(0.060, 0.0370, 0.0110), cut(0.845, 0.0300, 0.0082), [(0.0, 0.0, RS_TIP)]], ['rs_far', 'rs_ridge', 'rs_far'] * 2)
    box = [(-0.069, 0.074, 0.010), (0.069, 0.074, 0.010), (0.045, 0.040, 0.013), (-0.045, 0.040, 0.013)]
    for s in (1, -1):
        q = [(s * t, y, z) for y, z, t in box]
        out.append(('rs_bronze', q, _rs_out(q, (s, 0, 0))))
    for (y0, z0, t0), (y1, z1, t1) in zip(box, box[1:] + box[:1]):
        q = [(t0, y0, z0), (t1, y1, z1), (-t1, y1, z1), (-t0, y0, z0)]
        out.append(('rs_bronze', q, _rs_out(q, (0, (y0 + y1) / 2, (z0 + z1) / 2 - 0.057))))
    out += rs_faces([rs_oval(0.042, 0.0145, 0.0165, 3), rs_oval(-0.224, 0.0145, 0.0165, 3)], ['rs_cord'] * 3)
    a, b = rs_oval(-0.216, 0.029, 0.031, 4), rs_oval(-0.240, 0.029, 0.031, 4)
    return out + rs_faces([a, b], ['rs_bronze'] * 4) + rs_cap(b, 'rs_bronze', -1)


def rs_scabbard():
    """鞘口在原點, 往 +z 是鞘尖 (掛在 scabbard 骨, 位置和原本的 Scabbard 一樣)"""
    def at(z):
        k = z / 0.95
        return 0.0145 - 0.0030 * k, 0.0425 - 0.0085 * k      # 半厚 (左手就垂在旁邊, 不能再厚), 半寬
    out = rs_faces([rs_hex(z, *at(z)) for z in (0.0, 0.95)], ['rs_lacq'] * 6)
    for z0, z1, mat, fat in ((-0.006, 0.050, 'rs_bronze', 0.0025), (0.165, 0.215, 'rs_bronze', 0.0025), (0.445, 0.470, 'rs_cord', 0.0018),
                             (0.505, 0.530, 'rs_cord', 0.0018), (0.880, 0.958, 'rs_bronze', 0.0025)):      # 鞘口、掛劍的璏、兩道朱漆、鞘尖的珌
        r = [rs_hex(z, at(max(z, 0))[0] + fat, at(max(z, 0))[1] + fat) for z in (z0, z1)]
        out += rs_faces(r, [mat] * 6) + (rs_cap(r[0], mat, -1) if z0 > 0 else []) + rs_cap(r[1], mat, 1)
    t, w = at(0)
    lip, hole = rs_hex(-0.006, t + 0.0025, w + 0.0025), rs_hex(-0.006, t - 0.003, w - 0.005)
    for i in range(6):
        q = [lip[i], lip[(i + 1) % 6], hole[(i + 1) % 6], hole[i]]
        out.append(('rs_bronze', q, _rs_out(q, (0, 0, -1))))
    out += rs_cap(rs_hex(-0.005, t - 0.003, w - 0.005), 'rs_grip', -1)                                   # 鞘口裡面是黑的
    x0, x1 = at(0.19)[0] + 0.002, at(0.19)[0] + 0.009                                                    # 璏: 鞘外側穿帶子的銅件
    b = [(x0, -0.012, 0.150), (x0, 0.012, 0.150), (x0, 0.012, 0.230), (x0, -0.012, 0.230)]
    c = [(x1, -0.011, 0.160), (x1, 0.011, 0.160), (x1, 0.011, 0.220), (x1, -0.011, 0.220)]
    out.append(('rs_bronze', c, _rs_out(c, (1, 0, 0))))
    for i in range(4):
        q = [b[i], b[(i + 1) % 4], c[(i + 1) % 4], c[i]]
        mid = [sum(p[k] for p in q) / 4 for k in (1, 2)]
        out.append(('rs_bronze', q, _rs_out(q, (0, mid[0], mid[1] - 0.190))))
    return out


def rs_scabbard_far():
    """16 公尺外用: 四角的鞘身, 兩頭是銅的"""
    r = [[(t, w, z), (t, -w, z), (-t, -w, z), (-t, w, z)] for z, t, w in ((0.0, 0.0135, 0.0420), (0.055, 0.0130, 0.0410), (0.880, 0.0105, 0.0350), (0.955, 0.0100, 0.0340))]
    out = []
    for a, b, mat in ((r[0], r[1], 'rs_bronze'), (r[1], r[2], 'rs_lacq'), (r[2], r[3], 'rs_bronze')):
        out += rs_faces([a, b], [mat] * 4)
    return out + rs_cap(r[0], 'rs_grip', -1) + rs_cap(r[3], 'rs_bronze', 1)


def rs_shade():
    """烘貼圖用的細節 (遊戲檔只用上面的底色)"""
    for n in ('rs_edge', 'rs_steel', 'rs_ridge', 'rs_far'):
        shade(n, var=0.14, nscale=30, bump=0.08, bscale=700, rvar=0.10, stretch=(1, 1, 0.15), ao=0.30)
    shade('rs_bronze', var=0.26, nscale=40, bump=0.30, bscale=420, rvar=0.18, bevel=0.0010, ao=0.60)
    shade('rs_cord', var=0.20, nscale=60, bump=0.90, bscale=900, rvar=0.05, dirt=0.20, ao=0.60)
    shade('rs_grip', var=0.20, nscale=40, bump=0.45, bscale=500, rvar=0.10, ao=0.60)
    shade('rs_lacq', var=0.16, nscale=14, bump=0.12, bscale=420, rvar=0.14, bevel=0.0010, ao=0.40, coat=0.35)


def rs_join(parts):
    """(材質, 頂點, 面) 併成一份: 同一個位置的頂點共用"""
    at, verts, faces = {}, [], []
    for mat, v, fs in parts:
        ids = []
        for q in v:
            k = tuple(round(x, 5) for x in q)
            if k not in at:
                at[k] = len(verts)
                verts.append(q)
            ids.append(at[k])
        faces += [(mat, [ids[i] for i in f]) for f in fs]
    return verts, faces
