"""同一系列的兵種共用一個 .bin: 把幾個 .gltf 的緩衝區合併, 內容相同的資料 (同一件甲、同一雙手、同一套動作) 只存一份。
用法:  python pack_shared.py            (不需要 Blender; 在 build_*.py 和 make_lod.py 之後跑)

    nu_bing / gong_bing / chang_ji / dun_bing / qin_ruishi / zhong_qibing / zhao_qishe / qi_jiji / chu_xijia .gltf  ->  bu_zu.bin
    ji_bing / che_bing .gltf                                                    ->  ji_che.bin
    lod/ 底下同樣的兩組, 每一級各一個 (bu_zu_lod1.bin ...)

.gltf 仍然是一個兵種一個, 用法不變; 只是 buffers[0].uri 指到共用的檔, 原本各自的 .bin 刪掉。
順便把所有 .gltf 的 JSON 壓成一行 (省四成)。"""
import json, os, hashlib, glob

HERE = os.path.dirname(os.path.abspath(__file__))
GROUPS = {'bu_zu': ['nu_bing', 'gong_bing', 'chang_ji', 'dun_bing', 'qin_ruishi', 'zhong_qibing', 'zhao_qishe', 'qi_jiji', 'chu_xijia', 'qi_jiji_lan', 'han_jinnu', 'yan_beiqi', 'zhu_jiang', 'jiang_qibing', 'qin_ruishi_hei'],
          'ji_che': ['ji_bing', 'che_bing']}


def dump(path, j):
    with open(path, 'w') as f:
        json.dump(j, f, separators=(',', ':'), ensure_ascii=False)


def pack(folder, out, names):
    paths = [os.path.join(HERE, folder, n + '.gltf') for n in names]
    if not all(os.path.exists(p) for p in paths):
        return
    docs = [json.load(open(p)) for p in paths]
    if all(j['buffers'][0]['uri'] == out for j in docs):
        return                                                  # 已經打包過
    blob, where, before, old = bytearray(), {}, 0, set()
    for p, j in zip(paths, docs):
        assert len(j['buffers']) == 1
        src = os.path.join(os.path.dirname(p), j['buffers'][0]['uri'])
        old.add(src)
        data = open(src, 'rb').read()
        before += len(data)
        for v in j['bufferViews']:
            o = v.get('byteOffset', 0)
            chunk = data[o:o + v['byteLength']]
            key = hashlib.sha1(chunk).digest()
            if key not in where:
                where[key] = len(blob)
                blob += chunk + b'\0' * (-len(chunk) % 4)        # 每段對齊到 4 位元組
            v['byteOffset'] = where[key]
    dst = os.path.join(HERE, folder, out)
    open(dst, 'wb').write(blob)
    for p, j in zip(paths, docs):
        j['buffers'][0] = {'uri': out, 'byteLength': len(blob)}
        dump(p, j)
    for s in old - {dst}:
        os.remove(s)
    print(f'{os.path.join(folder, out)}: {len(names)} files, {before / 1e6:.1f} MB -> {len(blob) / 1e6:.1f} MB')


if __name__ == '__main__':
    for g, units in GROUPS.items():
        pack('', g + '.bin', units)
        for l in (1, 2, 3):
            pack('lod', f'{g}_lod{l}.bin', [f'{u}_lod{l}' for u in units])
    n = 0
    for p in glob.glob(os.path.join(HERE, '**', '*.gltf'), recursive=True):
        if os.sep + 'renders' + os.sep in p:
            continue
        s = open(p).read()
        if '\n' in s:
            dump(p, json.loads(s))
            n += 1
    print('minified', n, '.gltf')
