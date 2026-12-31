# 獨立的箭與弩矢 (射出去用) —— 由 build_bu_zu.py 以 exec 載入, 排在所有零件之後
#   匯出: weapons/arrow.gltf、weapons/bolt.gltf; 原點在桿的正中央, +Y = 飛行方向 (鏃), 單位公尺
#   箭全長 0.80 (鏃尖 y = +0.40, 括 y = -0.40); 弩矢全長 0.42 (鏃尖 y = +0.21, 尾 y = -0.21)
PROJ_C = {'Arrow': Vector((1.00, 0.0, 1.00)), 'Bolt': Vector((1.25, 0.0, 1.00))}      # 建在角色旁邊的空位, 匯出時移回原點


def projectile(name, L, r, head, vane_l, vane_w, vanes):
    P = part(name, 'prop.R', 'Weapons')
    M = T(PROJ_C[name]) @ Rx(90, 4)                      # 區域 z = 飛行方向 (世界 -Y)
    h = L / 2
    z1 = h - head                                        # 鏃的根部
    loft(P, [(0, 0, -h + 0.004, r * 0.80, r * 0.80), (0, 0, -h + 0.012, r, r), (0, 0, z1, r, r)], 'wood', seg=8, M=M, caps=(True, False))
    for sg in (1, -1):                                   # 括 (搭弦的缺口): 桿尾分成兩片
        loft(P, [(sg * r * 0.55, 0, -h + 0.005, r * 0.42, r * 0.80), (sg * r * 0.58, 0, -h - 0.006, r * 0.38, r * 0.70)], 'wood', seg=6, M=M)
    loft(P, [(0, 0, z1 - 0.004, r * 1.05, r * 1.05), (0, 0, z1 + 0.002, r * 1.45, r * 1.45), (0, 0, z1 + head * 0.30, r * 1.20, r * 1.20),
             (0, 0, z1 + head * 0.34, r * 0.9, r * 0.9)], 'bronze', seg=8, M=M, caps=(True, False))                 # 鋌與關
    for q in range(3):                                   # 三翼鏃
        Mq = M @ Rz(120 * q, 4)
        loft(P, [(0, r * 0.9, z1 + head * 0.28, 0.0009, r * 0.9), (0, r * 2.1, z1 + head * 0.42, 0.0011, r * 2.1),
                 (0, r * 1.5, z1 + head * 0.72, 0.0010, r * 1.5), (0, r * 0.25, z1 + head, 0.0004, r * 0.25)], 'bronze', seg=4, M=Mq, n=1.0, smooth=False)
    loft(P, [(0, 0, z1 + head * 0.30, r * 0.85, r * 0.85), (0, 0, z1 + head * 0.70, r * 0.55, r * 0.55), (0, 0, z1 + head, 0.0005, 0.0005)],
         'bronze', seg=6, M=M, smooth=False)
    z0 = -h + 0.030                                      # 羽的後端
    for q in range(vanes):
        Mq = M @ Rz(360 / vanes * q + 30, 4)
        pts = [Vector((0, r + 0.0002, z0 + vane_l * k / 6)) for k in range(7)]
        wd = [vane_w * (0.55, 0.92, 1.0, 0.96, 0.82, 0.55, 0.10)[k] for k in range(7)]
        tube(P, [p_ + Vector((0, wd[k] / 2, 0)) for k, p_ in enumerate(pts)], [(0.0005, max(wd[k] / 2, 0.0006)) for k in range(7)], 'fletch', seg=4,
             normals=[Vector((1, 0, 0))] * 7, M=Mq, smooth=False)
    for za, zb in ((z0 - 0.012, z0 - 0.002), (z0 + vane_l + 0.002, z0 + vane_l + 0.014), (z1 - 0.030, z1 - 0.006)):   # 纏線
        loft(P, [(0, 0, za, r + 0.0007, r + 0.0007), (0, 0, zb, r + 0.0007, r + 0.0007)], 'string', seg=8, M=M, caps=(False, False))
    return P


projectile('Arrow', 0.80, 0.0036, 0.058, 0.095, 0.014, 3)
projectile('Bolt', 0.42, 0.0052, 0.062, 0.070, 0.012, 2)
PROJ_FILES = [(n, n.lower(), Rz(180, 4) @ T(-c)) for n, c in PROJ_C.items()]
