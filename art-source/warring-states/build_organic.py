"""用 SDF 雕出有機部位 (頭/臉、鬍鬚眉毛、手臂、手、靴), 存成 organic/*.npz 給 build_wei_wuzu.py 使用。
需要: numpy scipy scikit-image bpy      用法: python build_organic.py [head hair arm hand boot]
"""
import sys, os
import numpy as np
import bpy, bmesh
from sdf_tools import *
from dims import *
from face_variants import FACES, paint, strands

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'organic')
os.makedirs(OUT, exist_ok=True)
SKIN = np.array([0.42, 0.25, 0.16], dtype=F)       # 線性色: 日曬過的膚色


# 臉的參數在 face_variants.py (a-h 八種)
# 人像上的特徵點 (faces.png 的像素座標); 成對的是 (畫面左, 畫面右) = (角色右, 角色左)
MARKS = {
    'a': dict(eye_o=((118, 360), (337, 358)), eye_i=((180, 368), (268, 368)), eye_t=((150, 353), (302, 353)),
              eye_b=((150, 371), (302, 371)), brow_i=((187, 325), (253, 325)), brow_m=((133, 313), (320, 312)),
              brow_o=((90, 317), (360, 317)), alar=((180, 460), (270, 460)), mouth=((163, 533), (282, 533)),
              sub=(230, 475), tip=(230, 443), slit=(230, 528), lip_t=(230, 513), lip_b=(230, 563), chin=(230, 617),
              glab=(224, 322), w_eye=(62, 400), w_mouth=(82, 370), w_jaw=(110, 337)),
    'b': dict(eye_o=((565, 358), (785, 357)), eye_i=((628, 365), (715, 365)), eye_t=((598, 350), (748, 350)),
              eye_b=((598, 367), (748, 367)), brow_i=((635, 327), (701, 325)), brow_m=((581, 310), (768, 307)),
              brow_o=((533, 317), (808, 317)), alar=((626, 457), (720, 457)), mouth=((608, 532), (735, 530)),
              sub=(675, 475), tip=(678, 440), slit=(675, 527), lip_t=(675, 512), lip_b=(675, 558), chin=(675, 628),
              glab=(669, 322), w_eye=(515, 835), w_mouth=(526, 811), w_jaw=(558, 788)),
    'c': dict(eye_o=((1011, 358), (1233, 357)), eye_i=((1074, 365), (1161, 365)), eye_t=((1044, 350), (1196, 350)),
              eye_b=((1044, 367), (1196, 367)), brow_i=((1083, 327), (1149, 325)), brow_m=((1026, 307), (1216, 307)),
              brow_o=((983, 315), (1258, 317)), alar=((1071, 457), (1169, 457)), mouth=((1053, 530), (1188, 530)),
              sub=(1123, 475), tip=(1126, 437), slit=(1123, 527), lip_t=(1123, 512), lip_b=(1123, 560), chin=(1123, 630),
              glab=(1117, 322), w_eye=(963, 1286), w_mouth=(976, 1266), w_jaw=(996, 1249)),
}
TEX_X, TEX_Z, TEX_PPM = (-0.100, 0.100), (-0.155, 0.095), 3200       # 臉部貼圖涵蓋的範圍 (頭部局部座標) 和解析度
BROWS = [(0.009, -0.085, 0.0140, 0.0030), (0.022, -0.086, 0.0190, 0.0036),
         (0.036, -0.082, 0.0205, 0.0030), (0.050, -0.072, 0.0160, 0.0012)]
SCAR = ((0.019, -0.084, -0.016), (0.041, -0.064, -0.058))        # 左頰的舊刀疤 (局部座標 +X = 角色左側)
FACE = {}


def fp(k, d=1.0):
    return FACE.get(k, d)


def EC():
    """眼球中心 (雕刻用的未變形座標)"""
    return (EYE[0] + fp('eye_dx', 0), EYE[1], EYE[2])


def warp(X, Y, Z):
    """臉的整體長寬: 實際座標 -> 雕刻座標 (寬度整個縮放, 長度只拉眼睛以下)"""
    return X / fp('face_w'), Y, np.where(Z < 0, Z / fp('face_l'), Z)


def decimate(v, f, target, smooth=0):
    me = bpy.data.meshes.new('tmp')
    me.from_pydata(v.tolist(), [], f.tolist())
    if smooth:
        bm = bmesh.new()
        bm.from_mesh(me)
        for _ in range(smooth):
            bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.to_mesh(me)
        bm.free()
    ob = bpy.data.objects.new('tmp', me)
    bpy.context.scene.collection.objects.link(ob)
    if target < len(f):
        m = ob.modifiers.new('d', 'DECIMATE')
        m.ratio = target / len(f)
    em = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    vv = np.empty(len(em.vertices) * 3, dtype=F)
    em.vertices.foreach_get('co', vv)
    em.calc_loop_triangles()
    ff = np.empty(len(em.loop_triangles) * 3, dtype=np.int32)
    em.loop_triangles.foreach_get('vertices', ff)
    bpy.data.objects.remove(ob)
    return vv.reshape(-1, 3), ff.reshape(-1, 3)


# =============================================================================
# 頭 (局部座標, 真實尺寸; 原點在兩眼中心高度)
# =============================================================================
def eye_lens(AX, Y, Z):
    """杏仁形眼裂 (兩球交集), 外眼角略上揚"""
    u, w = AX - EC()[0], Z - EYE[2] + 0.0010
    th = np.radians(fp('eye_tilt', 6.0))
    u2, w2 = u * np.cos(th) + w * np.sin(th), -u * np.sin(th) + w * np.cos(th)
    yy = Y + 0.0745
    a, R = fp('eye_a', 0.0128) * fp('eye_s'), fp('eye_R', 0.0175) * fp('eye_s')
    return np.maximum(L(u2, yy, w2 - a) - R, L(u2, yy, w2 + a) - R)


def head_skin(X, Y, Z, parts=None):
    return _skin(*warp(X, Y, Z), parts)


def _skin(X, Y, Z, parts=None):
    AX = np.abs(X)
    nl, npj, mw = fp('nose_len', 0), fp('nose_proj', 0), fp('mouth_w')
    jw, nw, nt, lt, age, ck, bw = fp('jaw_w'), fp('nose_w'), fp('nose_t'), fp('lip_t'), min(fp('age'), 1.25), fp('cheek'), fp('brow')      # 皺紋刻太深會變成洞, 再老就靠貼圖
    d = ell(X, Y, Z, (0, 0.008, 0.035), (0.076, 0.090, 0.088))                          # 顱
    d = smin(d, ell(X, Y, Z, (0, -0.028, -0.040), (0.060 * fp('mid_w'), 0.058, 0.068)), 0.030)        # 中臉
    d = smin(d, ell(X, Y, Z, (0, -0.032, -0.082), (0.043 * jw, 0.050, 0.035)), 0.022)   # 下顎
    d = smin(d, sph(AX, Y, Z, (0.041 * jw, -0.002, -0.074), 0.015 * fp('jaw_r')), 0.022)              # 下顎角
    d = smin(d, ell(X, Y, Z, (0, -0.069, -0.100 + fp('chin_z', 0)), (0.025 * fp('chin_w'), 0.020, 0.020 - fp('chin_z', 0) * 0.5)), 0.018)       # 下巴
    d = smin(d, ell(AX, Y, Z, (0.049, -0.047, -0.022), (0.020 * ck, 0.018 * ck, 0.014 * ck)), 0.020)  # 顴骨
    d = smin(d, cap(AX, Y, Z, (0.010, -0.077, 0.019), (0.046, -0.067, 0.021), 0.009 * bw, 0.008 * bw), 0.012)   # 眉弓
    d = smin(d, sph(X, Y, Z, (0, -0.076, 0.017), 0.010), 0.010)                         # 眉間
    d = smax(d, -sph(AX, Y, Z, (EC()[0], -0.089, -0.002), 0.014), 0.010)                  # 眼窩
    d = smin(d, sph(AX, Y, Z, EC(), 0.0142), 0.005)                                      # 眼瞼
    # 鼻
    d = smin(d, cap(X, Y, Z, (0, -0.073 - npj * 0.6, 0.004), (0, -0.102 - npj, -0.035 + nl), 0.0068 * nw, 0.0092 * nw), 0.010)
    d = smin(d, sph(X, Y, Z, (0, -0.1040 - npj, -0.0385 + nl), 0.0092 * nt), 0.008)
    d = smin(d, ell(AX, Y, Z, (0.0125 * nw, -0.0915, -0.0425 + nl), (0.0080 * nw, 0.0100, 0.0070)), 0.008)
    nostril = ell(AX, Y, Z, (0.0072 * nw, -0.097, -0.0492 + nl), (0.0042 * nw, 0.0062, 0.0036))
    if fp('fat', 0):                                 # 有肉的臉頰和下頷
        ft = fp('fat', 0)
        d = smin(d, ell(AX, Y, Z, (0.036, -0.047, -0.050), (0.025 * ft, 0.025 * ft, 0.031 * ft)), 0.022)
        d = smin(d, ell(X, Y, Z, (0, -0.040, -0.104), (0.040 * ft, 0.036 * ft, 0.020 * ft)), 0.022)
    d = smax(d, -nostril, 0.003)
    # 口 (嘴角略下垂)
    ZM = Z + 3.0 * X * X
    d = smin(d, ell(X, Y, Z, (0, -0.068, -0.070), (0.030, 0.024, 0.024)), 0.020)
    lips = np.minimum(ell(X, Y, ZM, (0, -0.0875, -0.0664), (0.0235 * mw, 0.0094, 0.0052 * lt)),
                      ell(X, Y, ZM, (0, -0.0865, -0.0752), (0.0190 * mw, 0.0096, 0.0066 * lt)))
    d = smin(d, lips, 0.004)
    slit = ell(X, Y, ZM, (0, -0.095, -0.0708), (0.027 * mw, 0.009, 0.0011))
    d = smax(d, -slit, 0.0015)
    # 頸 / 耳
    d = smin(d, cap(X, Y, Z, (0, 0.012, -0.05), (0, 0.030, -0.24), 0.050, 0.056), 0.030)
    d = smin(d, ell(AX, Y, Z, (0.074, 0.012, -0.010), (0.007, 0.016, 0.030)), 0.006)
    # 細部凹凸
    d = d + 0.0030 * age * gauss(cap(AX, Y, Z, (0.017, -0.087, -0.046), (0.031, -0.076, -0.075), 0), 0.0032)   # 法令紋
    d = d + 0.0016 * gauss(cap(X, Y, Z, (0, -0.094, -0.054), (0, -0.095, -0.062), 0), 0.0026)            # 人中
    d = d + 0.0022 * age * gauss(cap(AX, Y, Z, (0.018, -0.077, -0.013), (0.041, -0.069, -0.016), 0), 0.0036)   # 淚溝
    d = d + 0.0018 * age * gauss(cap(AX, Y, Z, (0.0045, -0.086, 0.010), (0.0050, -0.086, 0.024), 0), 0.0018)   # 皺眉紋
    d = d + 0.0048 * fp('hollow') * gauss(sph(AX, Y, Z, (0.045, -0.050, -0.058), 0), 0.016)                             # 頰凹
    d = d + 0.0030 * gauss(sph(AX, Y, Z, (0.062, -0.040, 0.020), 0), 0.015)                              # 太陽穴
    d = d + 0.0009 * fp('crease') * gauss(sph(AX, Y, Z, EC(), 0) - 0.0152, 0.0011) * sstep(0.002, 0.006, Z - EYE[2])     # 上眼瞼摺
    d = d - 0.0011 * age * gauss(sph(AX, Y, Z, (0.031, -0.079, -0.0135), 0), 0.0055)                           # 眼袋
    d = d + 0.0022 * gauss(cap(X, Y, Z, (-0.012, -0.084, -0.0855), (0.012, -0.084, -0.0855), 0), 0.0045) # 頦唇溝
    d = d + 0.0010 * age * gauss(cap(AX, Y, Z, (0.047, -0.066, 0.000), (0.058, -0.058, -0.004), 0), 0.0016)    # 魚尾紋
    d = d + 0.0010 * age * gauss(cap(AX, Y, Z, (0.047, -0.066, -0.004), (0.057, -0.058, -0.011), 0), 0.0016)
    d = d - 0.0016 * gauss(sph(AX, Y, Z, (0.050, -0.050, -0.020), 0), 0.012)                             # 顴骨更突
    d = d + 0.0005 * fbm(X, Y, Z, 260, 3)                                                                 # 皮膚不平整
    if fp('scar', 0):
        d = d + 0.0015 * gauss(cap(X, Y, Z, SCAR[0], SCAR[1], 0), 0.0014) - 0.0005 * gauss(cap(X, Y, Z, SCAR[0], SCAR[1], 0), 0.0034)
    lens = eye_lens(AX, Y, Z)
    d = smax(d, -lens, 0.0008)
    if parts is not None:
        parts.update(lips=lips, slit=slit, nostril=nostril, lens=lens)
    return d


def head_colors(v):
    X, Y, Z = warp(v[:, 0], v[:, 1], v[:, 2])
    AX = np.abs(X)
    p = {}
    _skin(X, Y, Z, p)
    col = np.tile(SKIN * np.array(fp('skin', (1, 1, 1)), dtype=F), (len(v), 1))
    age = fp('age')

    def mix(mask, c, amt=1.0):
        m = np.clip(mask * amt, 0, 1)[:, None]
        col[:] = col * (1 - m) + np.array(c, dtype=F) * m

    n1 = fbm(X, Y, Z, 180, 3)
    n2 = fbm(X, Y, Z, 45, 2)
    col *= (1 + 0.13 * n1 + 0.10 * n2)[:, None]
    mix(gauss(sph(AX, Y, Z, (0.040, -0.062, -0.030), 0), 0.024), (0.44, 0.17, 0.11), 0.55)       # 臉頰日曬
    mix(gauss(sph(X, Y, Z, (0, -0.100, -0.030), 0), 0.018), (0.45, 0.17, 0.11), 0.55)            # 鼻樑鼻頭
    mix(gauss(sph(AX, Y, Z, (0.074, 0.012, -0.010), 0), 0.02), (0.42, 0.17, 0.12), 0.5)          # 耳
    mix(gauss(sph(AX, Y, Z, (0.032, -0.080, -0.001), 0), 0.016), (0.19, 0.10, 0.08), 0.36)       # 眼窩陰影
    mix(gauss(sph(AX, Y, Z, (0.030, -0.079, -0.014), 0), 0.007), (0.20, 0.10, 0.09), min(0.5, 0.20 * age))       # 黑眼圈
    mix(gauss(cap(AX, Y, Z, (0.017, -0.087, -0.046), (0.031, -0.076, -0.075), 0), 0.0034), (0.17, 0.08, 0.055), min(0.6, 0.30 * age))   # 法令紋
    mix(gauss(cap(AX, Y, Z, (0.010, -0.090, -0.020), (0.015, -0.088, -0.044), 0), 0.006), (0.22, 0.11, 0.075), 0.26)   # 鼻側
    mix(gauss(cap(X, Y, Z, (-0.012, -0.084, -0.0855), (0.012, -0.084, -0.0855), 0), 0.005), (0.17, 0.08, 0.06), 0.34)   # 下唇下
    mix(gauss(sph(AX, Y, Z, (0.045, -0.050, -0.058), 0), 0.016), (0.24, 0.13, 0.09), 0.20)       # 頰凹
    mix(sstep(-0.095, -0.125, Z) * sstep(-0.06, -0.02, Y), (0.20, 0.11, 0.075), 0.55)            # 下巴底、頸部
    mix(np.clip(noise(X, Y, Z, 30, 30, 30, 5) + 0.15, 0, 1) * sstep(-0.10, -0.16, Z), (0.10, 0.075, 0.055), 0.6)   # 頸部汗垢
    # 鬍渣
    stub = sstep(-0.045, -0.060, Z) * sstep(-0.010, -0.040, Y) * (1 - sstep(-0.118, -0.135, Z))
    stub = np.maximum(stub, gauss(cap(AX, Y, Z, (0.0, -0.094, -0.058), (0.028, -0.084, -0.064), 0), 0.008))
    stub *= 0.55 + 0.9 * (noise(X, Y, Z, 900, 900, 900) + 0.5)
    mix(stub, (0.075, 0.06, 0.052), 0.80 * fp('stubble'))
    if fp('beard'):                                  # 鬢角到下顎的鬚根 (臉側不在人像投影的範圍)
        e = -0.052 + 0.95 * np.maximum(0, AX - 0.030)
        r = sstep(e + 0.004, e - 0.007, Z) * (1 - sstep(-0.012, 0.004, Y)) * (1 - sstep(0.000, 0.012, Z)) * (1 - sstep(-0.118, -0.135, Z))
        mix(r * (0.90 + 0.4 * noise(X, Y, Z, 700, 700, 700)), (0.026, 0.021, 0.018), 0.95)
    mix(1 - sstep(0.0, 0.0012, p['lips']), (0.31, 0.125, 0.105), 0.72)                           # 唇
    mix(1 - sstep(-0.0004, 0.0006, p['slit']), (0.07, 0.03, 0.025), 1.0)                         # 口縫
    mix(1 - sstep(-0.0005, 0.0008, p['nostril']), (0.06, 0.03, 0.02), 1.0)                       # 鼻孔
    brow = poly(AX, Y, Z, fp('brows', BROWS))
    if fp('scar', 0):
        sc = cap(X, Y, Z, SCAR[0], SCAR[1], 0)
        mix(gauss(sc, 0.0030), (0.30, 0.13, 0.10), 0.55)
        mix(gauss(sc, 0.0011), (0.50, 0.33, 0.27), 0.85)
    mix((1 - sstep(-0.0012, 0.0030, brow)) * (0.85 + 0.5 * noise(X, Y, Z, 260, 1100, 1100, 3.0)), (0.035, 0.028, 0.024), 0.9)   # 眉 (畫在皮膚上)
    upper = sstep(-0.001, 0.002, Z - EYE[2])
    mix((1 - sstep(0.0, 0.0014, np.abs(p['lens']))) * (0.45 + 0.55 * upper), (0.03, 0.02, 0.015), 0.9)   # 睫毛線
    mix(1 - sstep(-0.002, 0.0, p['lens'] + 0.0012), (0.30, 0.12, 0.10), 0.8)                     # 眼角內側
    return np.clip(col, 0, 1)


def face_hair(X, Y, Z):
    X, Y, Z = warp(X, Y, Z)
    AX = np.abs(X)
    sd = _skin(X, Y, Z)
    nm = noise(X, Y, Z, 420, 900, 1100, 5.0)
    nv = noise(X, Y, Z, 1100, 1100, 260, 9.0)        # 垂直條紋 (鬚)
    h = np.full(X.shape, 1.0, dtype=F)                # 眉在貼圖上, 這裡只有鬚
    ms = fp('mus')
    if ms:
        mus = poly(AX, Y, Z, [(0.000, -0.096, -0.0590, 0.0048 * ms), (0.015, -0.094, -0.0610, 0.0060 * ms),
                              (0.027, -0.086, -0.0670, 0.0050 * ms)] + ([(0.033, -0.079, -0.0800, 0.0022 * ms)] if ms > 0.8 else []))
        h = np.minimum(h, np.maximum(sd + 0.0006 - (0.0016 + nm * 0.0014) * sstep(0.0, -0.0022, mus), mus))
    g = fp('goat') or 0.55 * fp('tuft')
    if g:
        cz = fp('chin_z', 0)
        goat = np.minimum(ell(X, Y, Z, (0, -0.080, -0.101 + cz), (0.022 * g, 0.024, 0.021 * g)),
                          ell(X, Y, Z, (0, -0.088, -0.0850), (0.0075, 0.006, 0.0050)))
        h = np.minimum(h, np.maximum(sd + 0.0010 - (0.0024 + nv * 0.0022) * sstep(0.0, -0.005, goat), goat))
    if fp('beard'):                               # 絡腮鬍: 從鬢角沿下顎包到下巴, 留出嘴唇
        reg = ell(X, Y, Z, (0, -0.030, -0.082), (0.080, 0.072, 0.066))
        reg = np.maximum(reg, -ell(X, Y, Z, (0, -0.094, -0.0705), (0.0235, 0.018, 0.0100)))
        reg = np.maximum(reg, Z + 0.053 - 0.9 * np.maximum(0, AX - 0.028))
        reg = np.maximum(reg, np.maximum(Y + 0.004, -(Z + 0.112 + 0.45 * np.maximum(0, -Y - 0.034))))
        h = np.minimum(h, np.maximum(sd + 0.0012 - (0.0024 + nv * 0.0022 + 0.0026 * sstep(-0.085, -0.115, Z)) * sstep(0.0, -0.007, reg) * (0.62 + 0.38 * sstep(-0.058, -0.082, Z)), reg))
        if fp('long'):                               # 長髯的芯: 遠處 (低面數) 只剩這層, 也要看得出長鬍子
            core = ell(X, Y, Z, (0, -0.079, -0.142), (0.024, 0.0095, 0.050)) + nv * 0.006
            h = smin(h, core, 0.010)
    return np.maximum(h, -(sd + 0.0025))


def to_world(v):
    return (np.array(HEAD_C, dtype=F) + HEAD_S * v).astype(F)


def _faces():
    """要做哪幾張臉: 預設全部; 環境變數 FACES=b,c 只做指定的"""
    return [t for t in os.environ.get('FACES', ','.join(FACES)).split(',') if t in FACES]


def _srgb2lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def _lin2srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def face_texture(tag, v):
    """把人像對到頭模的正面: 特徵點對特徵點 (薄板樣條), 輸出一張和頭模正投影對齊的貼圖。回傳貼圖檔名和臉頰的平均色"""
    from scipy.interpolate import RBFInterpolator
    from scipy.ndimage import map_coordinates, gaussian_filter
    from PIL import Image
    fw, fl = fp('face_w'), fp('face_l')
    ex = EC()[0]
    th = np.radians(fp('eye_tilt', 6.0))
    a, R = fp('eye_a', 0.0128) * fp('eye_s'), fp('eye_R', 0.0175) * fp('eye_s')
    hw, hh = np.sqrt(R * R - a * a), R - a
    nw, nl, mw, lt = fp('nose_w'), fp('nose_len', 0), fp('mouth_w'), fp('lip_t')
    br = fp('brows', BROWS)

    def real(x, z):
        return (x * fw, z * fl if z < 0 else z)

    def width(z):
        m = (np.abs(v[:, 2] - z) < 0.003) & (v[:, 1] < 0.0)
        return float(np.abs(v[m, 0]).max())
    W = int(round((TEX_X[1] - TEX_X[0]) * TEX_PPM)); Hh = int(round((TEX_Z[1] - TEX_Z[0]) * TEX_PPM))
    gx, gz = np.meshgrid(np.linspace(TEX_X[0], TEX_X[1], W), np.linspace(TEX_Z[1], TEX_Z[0], Hh))
    img = _srgb2lin(np.asarray(Image.open(os.path.join(HERE, 'faces_src', 'faces_clean.png')).convert('RGB'), dtype=np.float64) / 255)

    def project(mk, flip):
        src, dst = [], []
        for i, s in enumerate((-1, 1)):
            pairs = [(real(s * (ex + hw * np.cos(th)), -0.001 + hw * np.sin(th)), mk['eye_o'][i]),
                     (real(s * (ex - hw * np.cos(th)), -0.001 - hw * np.sin(th)), mk['eye_i'][i]),
                     (real(s * ex, -0.001 + hh), mk['eye_t'][i]), (real(s * ex, -0.001 - hh), mk['eye_b'][i]),
                     (real(s * br[0][0], br[0][2]), mk['brow_i'][i]),
                     (real(s * (br[1][0] + br[2][0]) / 2, (br[1][2] + br[2][2]) / 2), mk['brow_m'][i]),
                     (real(s * br[3][0], br[3][2]), mk['brow_o'][i]),
                     (real(s * 0.0205 * nw, -0.0425 + nl), mk['alar'][i]),
                     (real(s * 0.0245 * mw, -0.0708 - 3.0 * (0.0245 * mw) ** 2), mk['mouth'][i]),
                     ((s * width(-0.0708 * fl), -0.0708 * fl), (mk['w_mouth'][i], mk['slit'][1])),
                     ((s * width(-0.093 * fl), -0.093 * fl), (mk['w_jaw'][i], (mk['lip_b'][1] + mk['chin'][1]) / 2))]
            if fp('brow_k') != 1:                             # 眉的粗細: 把人像上眉的上下緣拉開或收窄
                bx, bz = (br[1][0] + br[2][0]) / 2, (br[1][2] + br[2][2]) / 2
                for e in (-1, 1):
                    pairs.append((real(s * bx, bz + e * 0.0052 * fp('brow_k')), (mk['brow_m'][i][0], mk['brow_m'][i][1] - e * 13)))
            for p, q in pairs:
                src.append(p); dst.append(q)
        for p, q in ((real(0, -0.0500 + nl), mk['sub']), (real(0, -0.0360 + nl), mk['tip']), (real(0, -0.0708), mk['slit']),
                     (real(0, -0.0664 + 0.0052 * lt), mk['lip_t']), (real(0, -0.0752 - 0.0066 * lt), mk['lip_b']),
                     (real(0, -0.120 + fp('chin_z', 0)), mk['chin']), (real(0, 0.017), mk['glab'])):
            src.append(p); dst.append(q)
        # 特徵點以外 (額頭、頸) 用單純的等比例對應撐住
        cx = (mk['eye_t'][0][0] + mk['eye_t'][1][0]) / 2
        ey = (mk['eye_t'][0][1] + mk['eye_b'][0][1] + mk['eye_t'][1][1] + mk['eye_b'][1][1]) / 4
        S = (mk['eye_t'][1][0] - mk['eye_t'][0][0]) / (2 * ex * fw)
        for x, z in ((0, 0.060), (-0.05, 0.060), (0.05, 0.060), (-0.085, 0.040), (0.085, 0.040), (0, 0.095), (-0.1, 0.095), (0.1, 0.095),
                     (-0.07, -0.150), (0.07, -0.150), (0, -0.155), (-0.1, -0.08), (0.1, -0.08)):
            src.append((x, z)); dst.append((cx + x * S, ey - z * S))
        tps = RBFInterpolator(np.array(src, dtype=np.float64), np.array(dst, dtype=np.float64), kernel='thin_plate_spline')
        pix = tps(np.stack([(-gx if flip else gx).ravel(), gz.ravel()], 1))
        return np.stack([map_coordinates(img[:, :, c], [pix[:, 1], pix[:, 0]], order=1, mode='nearest') for c in range(3)], 1).reshape(Hh, W, 3)
    ck = (np.abs(np.abs(gx) - 0.034) < 0.012) & (gz < -0.020) & (gz > -0.050)       # 臉頰
    layers = []
    for who, w, flip in fp('photo'):
        im = project(MARKS[who], flip)
        layers.append((w, im / im[ck].mean(0)))                                       # 先把膚色拉到一樣再混
    ref = np.array([0.40, 0.215, 0.13])
    low = sum(w * gaussian_filter(im, (9, 9, 0)) for w, im in layers)                # 大形取混合, 毛孔和毛流只取主要那張, 才不會糊
    out = np.maximum(low * (layers[0][1] / np.maximum(gaussian_filter(layers[0][1], (9, 9, 0)), 1e-3)), 0) if len(layers) > 1 else layers[0][1]
    out = out * ref * np.array(fp('tone'))
    mean = out[ck].mean(0)
    k = fp('lum') / (0.2126 * mean[0] + 0.7152 * mean[1] + 0.0722 * mean[2])          # 當底色用: 把亮度壓到皮膚反照率的範圍
    out, mean = out * k, mean * k
    out = paint(out, gx / fw, np.where(gz < 0, gz / fl, gz), fp, SCAR)
    name = f'face_{tag}.png'
    Image.fromarray((_lin2srgb(out) * 255 + 0.5).astype(np.uint8)).save(os.path.join(OUT, name))
    return name, mean


def vert_normals(v, f):
    n = np.zeros_like(v, dtype=np.float64)
    fn = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    for k in range(3):
        np.add.at(n, f[:, k], fn)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def build_head():
    z0 = (1.445 - HEAD_C[2]) / HEAD_S
    for tag in _faces():
        FACE.clear()
        FACE.update(FACES[tag])
        v, f = mesh(head_skin, (-0.095, -0.125, z0), (0.095, 0.110, 0.130), 0.0008)
        v, f = decimate(v, f, 60000)
        name, mean = face_texture(tag, v)
        FACE['skin'] = tuple(float(c) for c in mean / (SKIN * np.array([0.84, 0.76, 0.70], dtype=F)))   # 貼圖以外的皮膚跟著人像的膚色
        col = head_colors(v)
        # 貼圖座標 (正投影) 和遮罩: 只用在朝前的臉部, 往側面、額頭上方、下巴底淡出; 眼裂邊緣留給畫上去的睫毛線
        X, Y, Z = v[:, 0], v[:, 1], v[:, 2]
        p = {}
        head_skin(X, Y, Z, p)
        n = vert_normals(v.astype(np.float64), f)
        if (n[:, 1] * (Y - 0.008)).sum() < 0:
            n = -n
        m = sstep(0.12, 0.50, -n[:, 1]) * (1 - sstep(0.060, 0.070, np.abs(X))) * (1 - sstep(0.042, 0.054, Z))
        m = m * sstep(-0.135, -0.118, Z) * sstep(0.0002, 0.0018, p['lens'])
        fuv = np.stack([(X - TEX_X[0]) / (TEX_X[1] - TEX_X[0]), (Z - TEX_Z[0]) / (TEX_Z[1] - TEX_Z[0]), m], 1).astype(F)
        np.savez_compressed(os.path.join(OUT, f'head_{tag}.npz'), v=to_world(v), f=f, col=col, fuv=fuv, tex=name,
                            eye=np.array([EC()[0] * fp('face_w'), EYE[1], EYE[2]], dtype=F))
        print('head', tag, len(v), len(f), 'tone', [round(float(c), 3) for c in FACE['skin']], flush=True)


def build_hair():
    """鬍鬚: hair_x.npz = 薄薄一層底 (v, f) + 毛束 (sv, sf, suv)。眉和鬍渣在貼圖上"""
    from dims import HEAD_S
    for tag in _faces():
        FACE.clear()
        FACE.update(FACES[tag])
        out = os.path.join(OUT, f'hair_{tag}.npz')
        if not (fp('mus') or fp('goat') or fp('tuft') or fp('beard')):
            if os.path.exists(out):
                os.remove(out)
            print('hair', tag, 'none', flush=True)
            continue
        hd = np.load(os.path.join(OUT, f'head_{tag}.npz'))
        loc = (hd['v'] - np.array(HEAD_C, dtype=F)) / HEAD_S
        sv, sf, suv = strands(loc, hd['f'], fp)
        d = dict(sv=to_world(sv), sf=sf, suv=suv)
        if True:                                     # 底層: 遠處 (低面數) 毛束拿掉以後就靠它
            wide = fp('beard')
            v, f = mesh(face_hair, (-0.072 if wide else -0.045, -0.120, -0.205 if fp('long') else -0.155), (0.072 if wide else 0.045, 0.004 if wide else -0.040, 0.010), 0.0008, close=2 if wide else 0)
            if wide:                                 # 小洞和碎屑減不掉, 低面數版本整張臉的面數會被它吃光而塌掉; 只准留嘴巴那個開口
                v, f = drop_specks(v, f)
                assert tunnels(f) <= 1, f'臉 {tag} 的鬍鬚底層有 {tunnels(f)} 個洞'
            v, f = decimate(v, f, 9000 if wide else 4000)
            d.update(v=to_world(v), f=f)
        np.savez_compressed(out, **d)
        print('hair', tag, 'under', len(d.get('f', ())), 'strands', len(sf), flush=True)


# =============================================================================
# 手臂 / 手 (左側, T-pose 世界座標; 手心向下, 握把軸沿 Y)
# =============================================================================
def arm(X, Y, Z):
    z = Z - AZ
    d = cap(X, Y, z, (SH - 0.03, 0, 0), (EL, 0, 0), 0.047, 0.040)
    d = smin(d, ell(X, Y, z, (SH + 0.16, -0.016, 0.0), (0.10, 0.030, 0.038)), 0.02)      # 二頭
    d = smin(d, ell(X, Y, z, (SH + 0.14, 0.018, 0.0), (0.12, 0.030, 0.038)), 0.02)       # 三頭
    d = smin(d, sph(X, Y, z, (EL - 0.004, 0.030, 0.0), 0.019), 0.015)                    # 鷹嘴
    d = smin(d, sph(X, Y, z, (EL, -0.002, 0.034), 0.015), 0.015)
    d = smin(d, sph(X, Y, z, (EL, -0.002, -0.034), 0.015), 0.015)
    d = smin(d, cap(X, Y, z, (EL, 0, 0), (WR, 0, 0), 0.038, 0.024), 0.02)
    d = smin(d, ell(X, Y, z, (EL + 0.085, -0.008, 0.012), (0.10, 0.034, 0.034)), 0.02)   # 肱橈肌/伸肌
    d = smin(d, ell(X, Y, z, (EL + 0.080, 0.006, -0.014), (0.10, 0.034, 0.032)), 0.02)   # 屈肌
    d = smin(d, ell(X, Y, z, (WR - 0.012, 0, 0), (0.036, 0.030, 0.019)), 0.012)          # 腕
    d = smin(d, sph(X, Y, z, (WR - 0.014, 0.026, 0.008), 0.008), 0.008)                  # 尺骨莖突
    return d


def _pol(ang, r, y):
    """握把軸周圍的極座標點 (0 度在上, 往 +X 轉)"""
    a = np.radians(ang)
    return (GRIP[0] + r * np.sin(a), y, GRIP[2] - AZ + r * np.cos(a))


FINGERS = [(-0.0300, 0.96, 0.0096), (-0.0100, 1.00, 0.0099), (0.0100, 0.95, 0.0094), (0.0285, 0.80, 0.0083)]


def hand(X, Y, Z, parts=None):
    z = Z - AZ
    gx, gz = GRIP[0], GRIP[2] - AZ
    d = ell(X, Y, z, (WR - 0.012, 0, 0), (0.036, 0.030, 0.019))
    d = smin(d, cap(X, Y, z, (WR - 0.08, 0, 0), (WR - 0.01, 0, 0), 0.027, 0.023), 0.01)
    d = smin(d, rbox(X, Y, z, (WR + 0.050, -0.001, -0.001), (0.047, 0.041, 0.0145), 0.012), 0.012)
    d = smin(d, ell(X, Y, z, (WR + 0.036, -0.030, -0.012), (0.030, 0.017, 0.014)), 0.010)       # 大魚際
    d = smin(d, ell(X, Y, z, (WR + 0.042, 0.033, -0.009), (0.036, 0.011, 0.012)), 0.008)        # 小魚際
    fing = None
    for yk, sc, ra in FINGERS:
        mcp = (gx + 0.020, yk, gz + 0.037)
        rr = GRIP_R + ra + 0.0005
        A = lambda a: 28 + (a - 28) * sc
        pip_, dip, tip = _pol(A(96), rr + 0.004, yk * 0.97), _pol(A(152), rr + 0.001, yk * 0.95), _pol(A(206), rr, yk * 0.94)
        fd = cap(X, Y, z, mcp, pip_, ra + 0.0006, ra)
        fd = smin(fd, cap(X, Y, z, pip_, dip, ra, ra * 0.93), 0.004)
        fd = smin(fd, cap(X, Y, z, dip, tip, ra * 0.93, ra * 0.82), 0.004)
        fd = smin(fd, sph(X, Y, z, pip_, ra + 0.0008), 0.003)                                   # 指節
        fd = smin(fd, sph(X, Y, z, mcp, ra + 0.0016), 0.004)
        fing = fd if fing is None else smin(fing, fd, 0.002)
    cmc, mcp = (WR + 0.022, -0.028, -0.012), (gx - 0.029, -0.046, gz + 0.017)
    ip, tip = (gx - 0.023, -0.050, gz - 0.016), (gx + 0.003, -0.050, gz - 0.027)
    th = cap(X, Y, z, cmc, mcp, 0.0135, 0.0118)
    th = smin(th, cap(X, Y, z, mcp, ip, 0.0118, 0.0105), 0.005)
    th = smin(th, cap(X, Y, z, ip, tip, 0.0105, 0.0088), 0.004)
    palm = d
    d = smin(smin(d, fing, 0.006), th, 0.007)
    d = smax(d, -(L(X - gx, z - gz) - (GRIP_R - 0.0003)), 0.002)                                # 握把孔
    if parts is not None:
        parts.update(palm=palm, fing=fing, thumb=th)
    return d


def skin_colors(v, extra=None):
    X, Y, Z = v[:, 0], v[:, 1], v[:, 2]
    col = np.tile(SKIN, (len(v), 1)) * (1 + 0.12 * fbm(X, Y, Z, 150, 3) + 0.12 * fbm(X, Y, Z, 30, 2))[:, None]
    if extra is not None:
        m = np.clip(extra, 0, 1)[:, None]
        col = col * (1 - m) + np.array((0.45, 0.20, 0.14), dtype=F) * m
    return np.clip(col, 0, 1).astype(F)


def build_arm():
    v, f = mesh(arm, (SH - 0.07, -0.075, AZ - 0.075), (WR - 0.045, 0.075, AZ + 0.075), 0.001)
    v, f = decimate(v, f, 9000)
    red = 0.35 * gauss(sph(v[:, 0], v[:, 1], v[:, 2], (EL, 0.03, AZ), 0), 0.03)
    np.savez_compressed(os.path.join(OUT, 'arm.npz'), v=v, f=f, col=skin_colors(v, red))
    print('arm', len(v), len(f))


def build_hand():
    v, f = mesh(hand, (WR - 0.050, -0.072, AZ - 0.085), (WR + 0.135, 0.060, AZ + 0.035), 0.0006)
    print('hand raw', len(v), len(f))
    v, f = decimate(v, f, 14000)
    p = {}
    hand(v[:, 0], v[:, 1], v[:, 2], p)
    w = sstep(0.001, 0.011, p['palm'])
    wf = np.where(p['fing'] < p['thumb'], w, 0).astype(F)
    wt = np.where(p['fing'] < p['thumb'], 0, w).astype(F)
    red = 0.30 * (1 - sstep(0.0, 0.004, np.abs(p['fing'] - 0.0)) * 0 - 1) * 0     # (保留)
    kn = np.zeros(len(v), dtype=F)
    for yk, sc, ra in FINGERS:
        kn = np.maximum(kn, gauss(sph(v[:, 0], v[:, 1], v[:, 2], (GRIP[0] + 0.020, yk, GRIP[2] + 0.047), 0), 0.010))
    np.savez_compressed(os.path.join(OUT, 'hand.npz'), v=v, f=f, col=skin_colors(v, 0.35 * kn), w_fingers=wf, w_thumb=wt)
    print('hand', len(v), len(f))


# =============================================================================
# 靴 (左腳, 世界座標)
# =============================================================================
BOOT_TOP = 0.405


def boot(X, Y, Z, parts=None):
    x = X - HIPX
    shaft = cap(x, Y, Z, (0, 0.004, 0.10), (0, 0.0, BOOT_TOP + 0.05), 0.047, 0.058)
    shaft = smin(shaft, ell(x, Y, Z, (0, 0.020, 0.300), (0.056, 0.060, 0.105)), 0.03)            # 小腿肚
    d = smin(shaft, ell(x, Y, Z, (0, 0.032, 0.058), (0.036, 0.044, 0.052)), 0.02)                # 踵
    d = smin(d, cap(x, Y, Z, (0, 0.0, 0.105), (0.004, -0.125, 0.048), 0.044, 0.032), 0.02)       # 腳背
    d = smin(d, ell(x, Y, Z, (0.004, -0.060, 0.040), (0.047, 0.105, 0.040)), 0.02)
    d = smin(d, ell(x, Y, Z, (0.007, -0.152, 0.031), (0.046, 0.055, 0.029)), 0.02)               # 趾
    # 皺褶 (踝) 與皮革起伏
    fold = np.sin(Z * 230 + 6 * noise(X, Y, Z, 30, 30, 30)) * gauss(Z - 0.135, 0.045) * sstep(0.03, -0.03, Y - 0.02 + 0 * Z)
    d = d + 0.0022 * fold + 0.0018 * fbm(X, Y, Z, 45, 2, 2.0)
    d = smax(d, Z - BOOT_TOP, 0.003)                                                             # 靴口
    d = smax(d, -Z + 0.004, 0.004)                                                               # 底
    out2 = smin(L(x, Y - 0.036) - 0.036, ell(x, Y, 0 * Z, (0.006, -0.10, 0.0), (0.050, 0.110, 1.0)), 0.03)
    sole = np.maximum(out2 - 0.0035, np.abs(Z - 0.007) - 0.007)
    d = smin(d, sole, 0.002)
    straps = np.minimum(np.abs(Z - 0.385), np.abs(Z - 0.150)) - 0.011
    band = np.maximum(shaft - 0.0045, straps)
    knot = np.minimum(sph(x, Y, Z, (0, -0.058, 0.385), 0.011), sph(x, Y, Z, (0.012, -0.049, 0.150), 0.010))
    band = np.minimum(band, knot)
    d = smin(d, band, 0.0015)
    if parts is not None:
        parts.update(sole=sole, band=band)
    return d


def build_boot():
    v, f = mesh(boot, (HIPX - 0.075, -0.225, -0.004), (HIPX + 0.075, 0.095, BOOT_TOP + 0.006), 0.001)
    print('boot raw', len(v), len(f))
    v, f = decimate(v, f, 14000)
    c = v[f].mean(axis=1)
    p = {}
    boot(c[:, 0], c[:, 1], c[:, 2], p)
    mat = np.where((p['sole'] < 0.0012) | (p['band'] < 0.0012), 1, 0).astype(np.int32)
    np.savez_compressed(os.path.join(OUT, 'boot.npz'), v=v, f=f, mat=mat)
    print('boot', len(v), len(f))

def bracer(X, Y, Z, parts=None):
    """護臂: 直接從手臂曲面往外長一層皮, 所以一定貼合"""
    a = arm(X, Y, Z)
    x0, x1 = EL + 0.085, WR - 0.014
    body = np.maximum(a - 0.0045 + 0.0008 * fbm(X, Y, Z, 60, 2, 4.0), np.maximum(x0 - X, X - x1))
    sx = np.minimum(np.minimum(np.abs(X - (x0 + 0.020)), np.abs(X - (x0 + x1) / 2)), np.abs(X - (x1 - 0.018))) - 0.0085
    band = np.maximum(a - 0.0078, sx)
    for xs in (x0 + 0.020, (x0 + x1) / 2, x1 - 0.018):
        band = np.minimum(band, rbox(X, Y, Z, (xs, 0.0, AZ + 0.045 - 0.08 * (xs - x0)), (0.011, 0.009, 0.006), 0.002))
    rim = np.maximum(a - 0.0065, np.minimum(np.abs(X - x0), np.abs(X - x1)) - 0.004)
    band = np.minimum(band, rim)
    if parts is not None:
        parts.update(band=band)
    return smin(body, band, 0.001)


def build_bracer():
    v, f = mesh(bracer, (EL + 0.07, -0.07, AZ - 0.07), (WR, 0.07, AZ + 0.07), 0.0008)
    v, f = decimate(v, f, 9000)
    c = v[f].mean(axis=1)
    p = {}
    bracer(c[:, 0], c[:, 1], c[:, 2], p)
    np.savez_compressed(os.path.join(OUT, 'bracer.npz'), v=v, f=f, mat=(p['band'] < 0.001).astype(np.int32))
    print('bracer', len(v), len(f))


# =============================================================================
# 赤腳 + 草鞋 (左腳, 世界座標)
# =============================================================================
SOLE = 0.013
TOES = [((-0.027, -0.118, 0.021), (-0.030, -0.176, 0.016), 0.0150, 0.0125), ((-0.007, -0.128, 0.019), (-0.009, -0.181, 0.013), 0.0105, 0.0088),
        ((0.009, -0.126, 0.018), (0.010, -0.172, 0.012), 0.0098, 0.0082), ((0.023, -0.119, 0.017), (0.025, -0.159, 0.011), 0.0092, 0.0076),
        ((0.036, -0.108, 0.016), (0.039, -0.143, 0.010), 0.0086, 0.0070)]


def barefoot(x, Y, Zf):
    d = cap(x, Y, Zf, (0, 0.010, 0.085), (0, 0.004, 0.260), 0.034, 0.040)                         # 踝 / 脛
    d = smin(d, ell(x, Y, Zf, (0.001, 0.038, 0.042), (0.031, 0.040, 0.043)), 0.022)               # 踵
    d = smin(d, sph(x, Y, Zf, (0.034, 0.014, 0.080), 0.013), 0.012)                               # 外踝
    d = smin(d, sph(x, Y, Zf, (-0.033, 0.006, 0.088), 0.013), 0.012)                              # 內踝
    d = smin(d, cap(x, Y, Zf, (0, 0.002, 0.082), (0.002, -0.098, 0.036), 0.035, 0.026), 0.022)    # 腳背
    d = smin(d, ell(x, Y, Zf, (0.006, -0.040, 0.026), (0.036, 0.078, 0.026)), 0.020)              # 足弓外側
    d = smin(d, ell(x, Y, Zf, (0.004, -0.108, 0.021), (0.046, 0.036, 0.020)), 0.018)              # 蹠球
    d = d + 0.010 * gauss(L(x + 0.030, (Y + 0.035) * 0.6, Zf - 0.004), 0.022)                     # 足弓內凹
    for a, b, ra, rb in TOES:
        t = cap(x, Y, Zf, a, b, ra, rb)
        t = smin(t, sph(x, Y, Zf, (b[0], b[1] + 0.003, b[2] - 0.001), rb * 1.10), 0.004)          # 趾腹
        d = smin(d, t, 0.0055)
    d = d + 0.0007 * fbm(x, Y, Zf, 70, 2, 7.0)
    return smax(d, -Zf, 0.003)


def sandal_foot(X, Y, Z, parts=None):
    x = X - HIPX
    Zf = Z - SOLE
    foot = barefoot(x, Y, Zf)
    out2 = smin(L(x, Y - 0.036) - 0.034, ell(x, Y, 0 * Z, (0.005, -0.090, 0.0), (0.052, 0.098, 1.0)), 0.035)   # 鞋底輪廓
    weave = 0.0011 * np.sin(Y * 300 + 1.5 * np.sin(x * 60))                                       # 橫向編的草繩
    sole = np.maximum(out2 - 0.004 + weave, np.abs(Z - SOLE / 2) - SOLE / 2 + 0.6 * weave)
    shell = np.abs(foot - 0.0026) - 0.0026                                                         # 貼著腳的繩帶
    twist = 0.0006 * np.sin((x - Y + Z) * 380)
    toe_band = np.maximum(shell, np.abs(Y + 0.100 + 0.25 * x) - 0.0060)                           # 橫過前掌的帶
    up = Zf > 0.012
    cross = []
    for sg in (1, -1):                                                                             # 腳背上交叉的兩道繩
        n = np.array((sg * 0.62, 0.70, 0.36)); n /= np.linalg.norm(n)
        dd = (x * n[0] + (Y + 0.030) * n[1] + (Zf - 0.062) * n[2])
        cross.append(np.where(up, np.maximum(shell, np.abs(dd) - 0.0042), 1.0))
    ankle = np.maximum(shell, np.abs(Zf - 0.100 + 0.30 * (Y - 0.01)) - 0.0048)                    # 繞踝的繩
    heel = np.where(Y > 0.030, np.maximum(shell, np.abs(x) - 0.0048), 1.0)                         # 踵後往下的繩
    heel = np.where(Zf < 0.090, heel, 1.0)
    rope = np.minimum(np.minimum(np.minimum(toe_band, cross[0]), np.minimum(cross[1], ankle)), heel)
    rope = rope + twist * sstep(0.004, 0.0, rope)
    rope = np.maximum(rope, -Zf + 0.001)
    knot = sph(x, Y, Zf, (0.002, -0.031, 0.112), 0.0070)
    rope = np.minimum(rope, knot)
    straw = np.minimum(sole, rope)
    d = smin(foot, straw, 0.0012)
    d = smax(d, Z - 0.205, 0.002)
    if parts is not None:
        nail = np.full_like(d, 1.0)
        for a, b, ra, rb in TOES:
            nail = np.minimum(nail, ell(x, Y, Zf, (b[0], b[1] + 0.004, b[2] + rb * 0.75), (rb * 0.75, rb * 0.95, rb * 0.55)))
        parts.update(straw=straw, nail=nail, foot=foot)
    return d


def build_foot():
    v, f = mesh(sandal_foot, (HIPX - 0.070, -0.205, -0.002), (HIPX + 0.070, 0.095, 0.210), 0.0008)
    print('foot raw', len(v), len(f))
    v, f = decimate(v, f, 24000)
    c = v[f].mean(axis=1)
    p = {}
    sandal_foot(c[:, 0], c[:, 1], c[:, 2], p)
    mat = (p['straw'] < p['foot'] + 0.0006).astype(np.int32)
    q = {}
    sandal_foot(v[:, 0], v[:, 1], v[:, 2], q)
    zf = v[:, 2] - SOLE
    red = 0.30 * gauss(zf, 0.012) + 0.25 * sstep(-0.110, -0.150, v[:, 1])                           # 腳底邊緣與趾尖偏紅
    col = skin_colors(v, red)
    nail = sstep(0.0012, -0.0006, q['nail'])[:, None]
    col = col * (1 - nail) + np.array((0.52, 0.40, 0.33), dtype=F) * nail
    dirt = (0.35 * sstep(0.05, 0.0, zf) * (0.6 + 0.4 * fbm(v[:, 0], v[:, 1], v[:, 2], 60, 2, 3.0)))[:, None]
    col = col * (1 - dirt) + np.array((0.16, 0.12, 0.09), dtype=F) * dirt
    np.savez_compressed(os.path.join(OUT, 'foot.npz'), v=v, f=f, mat=mat, col=np.clip(col, 0, 1).astype(F))
    print('foot', len(v), len(f), 'straw faces', int(mat.sum()))


if __name__ == '__main__':
    which = [a for a in sys.argv[1:] if not a.startswith('-')] or ['head', 'hair', 'arm', 'hand', 'boot', 'bracer']
    for w in which:
        globals()['build_' + w]()
