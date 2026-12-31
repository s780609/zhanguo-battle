"""把箭和弩矢轉成遊戲的 .bytes（只換格式和減面，不改形狀）。

用法：python build_arrows.py <bake.py 的輸出資料夾> <輸出資料夾>
原始模型是 art-source/warring-states/weapons 的 arrow、bolt，和 bu_zu.blend 裡的 Arrow、Bolt 相同。
原點在桿的正中央，+x 是飛行方向，單位公尺。三級精細度：完整、中等、遠處。
"""
import os
import struct
import sys

import bpy
import numpy as np

import build_units as B

LEVELS = 9999, 150, 48
LEG = 1      # 不會呼吸起伏的零件編號，站著時完全不動


def main(src, dst):
    B.UNIT = .5      # 桿只有七公釐粗，座標要記細一點
    bpy.ops.wm.open_mainfile(filepath=os.path.join(src, 'bu_zu.blend'))
    got = {}
    for name in ('Arrow', 'Bolt'):
        o = bpy.data.objects[name]
        me = o.data
        me.calc_loop_triangles()
        mats = [m.name for m in me.materials]
        v = np.array([p.co[:] for p in me.vertices])      # 箭尖朝 -y，pack 會轉成 +x
        t = np.array([x.vertices[:] for x in me.loop_triangles])
        m = np.array([x.material_index for x in me.loop_triangles])
        c = np.array([x.color[:3] for x in me.color_attributes['Bake'].data])
        wood = v[np.unique(t[m == mats.index('wood')])]
        mid = (wood.min(0) + wood.max(0)) / 2
        mid[1] = (v[:, 1].min() + v[:, 1].max()) / 2
        got[name.lower()] = (v - mid, t, m, c, mats)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name, (v, t, m, c, mats) in got.items():
        lift = np.array((0, 0, .1))      # pack 會把地面以下的壓平，先抬高再放回來
        joints, blocks = {}, []
        for n in LEVELS:
            v2, t2, m2, c2 = B.reduce(v + lift, t, m, c, n, .0002)
            q = B.pack(v2, t2, m2, c2, mats, {x: 1 for x in mats}, LEG, (0, 0, 0, 0), joints)
            q['v']['x'][:, :, 1] -= round(.1e4 / B.UNIT)
            blocks.append(q)
            x = q['v']['x'].reshape(-1, 3) * 1e-4 * B.UNIT
            print(name, len(q), '個三角形，範圍', x.min(0).round(4), x.max(0).round(4), flush=True)
        data = b'WUZ5' + struct.pack('<fi', B.UNIT, len(joints)) + b''.join(struct.pack('<5f', *j) for j in joints)
        data += struct.pack('<ii', 0, len(blocks)) + b''.join(struct.pack('<ii', 1, len(q)) + q.tobytes() + struct.pack('<i', 0) for q in blocks)
        open(os.path.join(dst, name + '.bytes'), 'wb').write(data)


if __name__ == '__main__':
    main(*sys.argv[1:])
