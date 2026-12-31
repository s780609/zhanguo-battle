"""只換臉的話, 臉以外的網格和 UV 應該和已發佈的完全一樣; 逐一比對。用法: python check_same.py 已發佈的資料夾 兵種..."""
import json, sys, os, hashlib
def meshes(d, u):
    p = os.path.join(d, u + '.gltf'); j = json.load(open(p)); b = open(os.path.join(os.path.dirname(p), j['buffers'][0]['uri']), 'rb').read()
    def raw(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        return b[o:o + v['byteLength']]
    return {n['name']: hashlib.sha1(b''.join(raw(q['attributes'][k]) for q in j['meshes'][n['mesh']]['primitives'] for k in ('POSITION', 'TEXCOORD_0'))).hexdigest() for n in j['nodes'] if 'mesh' in n}
old, *us = sys.argv[1:]; bad = 0
for u in us:
    a, b = meshes(old, u), meshes('.', u)
    h = lambda m: {k: v for k, v in m.items() if not k.startswith('Head_')}
    a, hb, b = h(a), [k for k in b if k.startswith('Head_')], h(b)
    diff = sorted(k for k in a.keys() | b.keys() if a.get(k) != b.get(k)); bad += len(diff)
    print(u, len(b), '件', '臉', hb, '不同:', diff or '無')
print('SAME' if not bad else 'DIFF', bad)
