"""把 horse_sdf.py 的馬身取成網格, 存成 organic/horse.npz (v, f, col)。 用法: python build_horse_organic.py"""
import os, sys
import numpy as np
import bpy, bmesh
from sdf_tools import *
import horse_sdf as H

HERE = os.path.dirname(os.path.abspath(__file__))
VOX = float(os.environ.get('VOX', '0.005'))
TARGET = int(os.environ.get('TRIS', '70000'))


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


def colors(v):
    """棗騮: 深赤褐的身體, 四肢下段、口鼻、耳緣發黑, 腹下與脅、口鼻周圍略淺"""
    X, Y, Z = v[:, 0], v[:, 1], v[:, 2]
    bay = np.array([0.098, 0.036, 0.016], dtype=F)
    light = np.array([0.165, 0.068, 0.031], dtype=F)
    dark = np.array([0.040, 0.014, 0.008], dtype=F)
    black = np.array([0.012, 0.010, 0.009], dtype=F)
    hoofc = np.array([0.060, 0.050, 0.040], dtype=F)
    n = fbm(X, Y, Z, 6, 3) + 0.5 * fbm(X, Y, Z, 30, 2)
    col = bay[None] * (1 + 0.30 * n)[:, None]
    k = np.clip(sstep(0.98, 0.80, Z) * sstep(0.70, 0.45, np.abs(Y)) * 0.55 + 0.45 * sstep(0.05, 0.45, n), 0, 1)[:, None]    # 腹下、脅 / 斑駁的亮處
    col = col * (1 - k) + light[None] * k
    k = (0.75 * sstep(-0.05, -0.40, n) + 0.5 * sstep(1.28, 1.40, Z) * sstep(-0.9, -0.3, Y))[:, None].clip(0, 1)            # 背線、暗處
    col = col * (1 - k) + dark[None] * k
    leg = sstep(0.60, 0.40, Z + 0.07 * fbm(X, Y, Z, 22, 2))[:, None]                                 # 黑肢
    col = col * (1 - leg) + black[None] * leg
    mz = gauss(np.maximum(sph(X, Y, Z, H.hpt(0.57, 0.03), 0.05), 0), 0.07)[:, None] * 0.92          # 口鼻
    col = col * (1 - mz) + black[None] * mz
    er = sstep(1.775, 1.83, Z)[:, None] * 0.85
    col = col * (1 - er) + black[None] * er
    hf = sstep(0.062, 0.052, Z + 0.004 * fbm(X, Y, Z, 60, 2))[:, None]
    col = col * (1 - hf) + (hoofc[None] * (1 + 0.6 * fbm(X * 3, Y * 3, Z * 0.2, 90, 2))[:, None]) * hf
    return np.clip(col, 0, 1).astype(F)


v, f = mesh(H.horse, (-0.40, -1.34, -0.012), (0.40, 0.84, 1.90), VOX)
print('raw', len(v), len(f), flush=True)
v, f = decimate(v, f, TARGET, smooth=2)
np.savez_compressed(os.path.join(HERE, 'organic', 'horse.npz'), v=v, f=f, col=colors(v))
print('horse', len(v), len(f), 'bbox', v.min(0).round(3), v.max(0).round(3))
