"""把 art-source/siege 的攻城零件寫成遊戲的 .bytes。

用法：python build_siege.py <輸出資料夾> [零件…]      不寫零件就全部做
零件的形狀在 art-source/siege（城牆和器械 siege_parts.py、房子 siege_town.py），格式見 docs/models.md。沒有染色、沒有頭，全部是同一個不會動的零件編號。
加 --blend <檔名> 另外存一份 Blender 檔，所有零件排開，頂點色在 Color。
"""
import os
import struct
import sys
from concurrent.futures import ProcessPoolExecutor

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'art-source', 'siege'))
import siege_parts as S  # noqa: E402
import numpy as np  # noqa: E402

STILL = 1      # 不會呼吸起伏的零件編號，站著時完全不動
VERTEX = np.dtype([('x', '<i2', 3), ('n', 'i1', 3), ('c', 'u1', 3)])
TRI = np.dtype([('joint', 'u1'), ('dye', 'u1'), ('v', VERTEX, 3)])


def pack(m, scale):
    """Mesh 轉成三角形的陣列；座標併到格點後沒有面積的丟掉。"""
    p, n, c = m.triangles()
    q = np.round(p / (1e-4 * scale)).astype(np.int64)
    assert np.abs(q).max() < 32768, '超出範圍，放大倍數要調大'
    area = np.linalg.norm(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]).astype(float), axis=1)
    flat = np.cross((q[:, 1] - q[:, 0]).astype(float), (q[:, 2] - q[:, 0]).astype(float))
    keep = (area > 0) & ((flat * n.sum(1)).sum(1) > 0)
    q, n, c = q[keep], n[keep], c[keep]
    out = np.zeros(len(q), TRI)
    out['v']['x'], out['v']['n'], out['v']['c'] = q, np.round(n * 127), np.round(c * 255)
    return out


def build(name):
    """一個零件的三級，回傳檔案內容和三角形數。"""
    scale = S.SCALE[name]
    lods = [pack(S.finish(name, l), scale) for l in range(3)]
    data = b'WUZ5' + struct.pack('<fi', scale, 1) + struct.pack('<5f', STILL, 0, 0, 0, 0) + struct.pack('<ii', 0, len(lods))
    for q in lods:
        data += struct.pack('<ii', 1, len(q)) + q.tobytes() + struct.pack('<i', 0)
    p = lods[0]['v']['x'].reshape(-1, 3) * 1e-4 * scale
    return name, data, [len(q) for q in lods], p.min(0), p.max(0)


def blend(path, names):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mat = bpy.data.materials.new('siege')
    mat.use_nodes = True
    node = mat.node_tree.nodes.new('ShaderNodeVertexColor')
    node.layer_name = 'Color'
    mat.node_tree.links.new(node.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    x = 0.0
    for name in names:
        for lod in range(3):
            m = S.finish(name, lod)
            me = bpy.data.meshes.new(f'{name}_LOD{lod}')
            v, loops = [], []
            for f in m.faces:
                loops.append(list(range(len(v), len(v) + len(f.p))))
                v += [(a, -c, b) for a, b, c in f.p.tolist()]      # Blender 是 z 向上
            me.from_pydata(v, [], loops)
            col = me.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER')
            col.data.foreach_set('color_srgb', np.concatenate([np.c_[np.clip(f.c, 0, 1), np.ones(len(f.c))] for f in m.faces]).ravel())
            o = bpy.data.objects.new(me.name, me)
            o.location = (x, lod * 30, 0)
            me.materials.append(mat)
            bpy.context.scene.collection.objects.link(o)
        x += 22
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(path), compress=True)


def main(args):
    save = None
    if '--blend' in args:
        i = args.index('--blend')
        save = args[i + 1]
        args = args[:i] + args[i + 2:]
    dst, names = args[0], args[1:] or list(S.PARTS)
    os.makedirs(dst, exist_ok=True)
    with ProcessPoolExecutor(min(len(names), os.cpu_count())) as pool:
        for name, data, tris, lo, hi in pool.map(build, sorted(names, key=lambda k: 'gate' not in k)):
            open(os.path.join(dst, f'siege-{name}.bytes'), 'wb').write(data)
            print(f'{name:12} {tris} 個三角形，{len(data) / 1024:.0f} KB，範圍 {lo.round(2)} {hi.round(2)}', flush=True)
    if save:
        blend(save, names)


if __name__ == '__main__':
    main(sys.argv[1:])
