"""重做大地圖的模型和圖集：python3 art-source/realm/build.py [輸出資料夾] [檔名…]

要裝 numpy、Pillow 和 bpy（只用它附的 mathutils 算遮蔽）。照片第一次會從 Poly Haven 下載到 cache/。"""
import io
import os
import sys
from multiprocessing import Pool

from PIL import Image

import atlas
from realm_core import bake, save
import realm_country
import realm_parts
import realm_sites

HERE = os.path.dirname(os.path.abspath(__file__))


def models():
    return {**realm_parts.models(), **realm_sites.models(), **realm_country.models()}


def one(job):
    name, out = job
    make, near = models()[name]
    around = near() if near else None
    lods = [bake(make(False), around), bake(make(True), around, rays=30)]
    return name, save(os.path.join(out, name + '.bytes'), lods), os.path.getsize(os.path.join(out, name + '.bytes'))


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '../../Assets/Resources/Art')
    names = sys.argv[2:]
    if not names:
        for a, n in zip(atlas.build(), ('realmatlas', 'realmatlasnormal')):
            with open(os.path.join(out, n + '.bytes'), 'wb') as f:
                f.write(a.tobytes())
    with Pool(4) as pool:
        for name, tris, size in pool.imap_unordered(one, [(n, out) for n in names or models()]):
            print(f'{name:24} {tris[0]:6} {tris[1]:6} 個三角形 {size // 1024:5} KB')
