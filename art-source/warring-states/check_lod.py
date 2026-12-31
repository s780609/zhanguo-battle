"""低面數版本有沒有塌掉: 在原模型的表面均勻取點, 量每一點離低面數版本的表面多遠。
(反過來量低面數的頂點抓不到: 塌掉的臉只剩幾個頂點, 會被旁邊完好的鬍鬚淹沒)
用法: python check_lod.py 資料夾 [模型...]   (不給模型 = lod/ 裡全部)。超過上限的列出來, 最後印 LOD_OK 或 LOD_BAD"""
import glob, json, os, sys
import numpy as np
import bpy                                        # 先載入 bpy 才有 mathutils
from mathutils.bvhtree import BVHTree
from sdf_tools import piece_of

LIMIT = {1: 0.008, 2: 0.012, 3: 0.022}            # 公尺: 95% 的點不能離得比這更遠
SMALL = ('Quiver', 'Tack', 'YanTack', 'YanPack', 'Harness', 'CavBowcase', 'JijiLanCrown', 'JiangBeast')      # 遠處故意拿掉皮帶、細繩、弓、細簪、獸牙、箭桿的物件, 只列出不算錯
HEAD = {1: 0.001, 2: 0.002, 3: 0.006}             # 臉要嚴格得多, 歪一點就不像人
T = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}


def meshes(p):
    j = json.load(open(p)); d = os.path.dirname(p)
    buf = [open(os.path.join(d, b['uri']), 'rb').read() for b in j['buffers']]

    def arr(i, w):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]
        return np.frombuffer(buf[v['buffer']], T[a['componentType']], a['count'] * w, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, w)
    out = {}
    for n in j['nodes']:
        if 'mesh' not in n:
            continue
        V, I, o = [], [], 0
        for q in j['meshes'][n['mesh']]['primitives']:
            v = arr(q['attributes']['POSITION'], 3); V.append(v); I.append(arr(q['indices'], 1).reshape(-1, 3).astype(int) + o); o += len(v)
        out[n['name']] = np.concatenate(V).astype(float), np.concatenate(I)
    return out


def points(name, v, t, n=1500):
    """按面積均勻取點; 鬍鬚的毛束 (每根十來個頂點) 低面數版本本來就拿掉, 不算"""
    if name.startswith('Head_'):
        k = piece_of(v, t); t = t[np.bincount(k)[k] > 30]
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1); r = np.random.default_rng(1)
    i = r.choice(len(t), n, p=area / area.sum()); u, w = r.random((2, n, 1)); f = u + w > 1; u, w = np.where(f, 1 - u, u), np.where(f, 1 - w, w)
    return a[i] + (b[i] - a[i]) * u + (c[i] - a[i]) * w


root, *want = sys.argv[1:]
want = want or sorted({os.path.basename(p)[:-10] for p in glob.glob(os.path.join(root, 'lod', '*_lod1.gltf'))})
bad = 0
for u in want:
    full = next(p for p in (os.path.join(root, d, u + '.gltf') for d in ('', 'heads', 'parts', 'weapons')) if os.path.exists(p))
    F, line = meshes(full), []
    pts = {}
    for k in (1, 2, 3):
        worst = (0, '')
        for name, (v, t) in meshes(os.path.join(root, 'lod', f'{u}_lod{k}.gltf')).items():
            if name not in F:
                continue
            if name not in pts:
                pts[name] = points(name, *F[name])
            tree = BVHTree.FromPolygons(v.tolist(), t.tolist())
            d = np.percentile([tree.find_nearest(tuple(q))[3] for q in pts[name]], 95)
            top = (HEAD if name.startswith('Head_') else LIMIT)[k]
            if d > top:
                small = name.startswith(SMALL) and name != 'HarnessPad'; bad += not small
                print(f"  {'--' if small else '!!'} {u} LOD{k} {name}: 差 {d * 1000:.1f} 公釐 (上限 {top * 1000:.0f}){' 故意拿掉小零件' if small else ''}")
            worst = max(worst, (d, name))
        line.append(f'LOD{k} {worst[0] * 1000:.1f} 公釐 ({worst[1]})')
    print(u, ' | '.join(line), flush=True)
print('LOD_BAD' if bad else 'LOD_OK', bad)
