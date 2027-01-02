"""重做戰場的樹和石頭：python3 art-source/field/build.py [輸出資料夾] [檔名…]

要裝 numpy 和 bpy（只用它附的 mathutils 算遮蔽）。全部約十幾秒。"""
import os
import sys
from multiprocessing import Pool

import field_rocks
import field_trees
from field_core import save

HERE = os.path.dirname(os.path.abspath(__file__))


def models():
    return {**field_trees.models(), **field_rocks.models()}


def one(job):
    name, out = job
    file = os.path.join(out, name + '.bytes')
    return name, save(file, models()[name]()), os.path.getsize(file)


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '../../Assets/Resources/Art')
    with Pool(4) as pool:
        for name, tris, size in pool.imap_unordered(one, [(n, out) for n in sys.argv[2:] or models()], 1):
            print(f'{name:16} {tris[0]:5} {tris[1]:4} 個三角形 {size // 1024:4} KB', flush=True)
