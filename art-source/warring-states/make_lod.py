"""由匯出的 .gltf 產生低面數版本 (LOD): 去掉細小的零件、減面, 骨架、蒙皮、動作、UV 和貼圖都沿用原檔。
用法:  python make_lod.py nu_bing.gltf horse.gltf ...     ->  lod/nu_bing_lod1.gltf、lod/nu_bing_lod2.gltf (+ .bin)
       不給檔名 = 所有人物和馬, 加上可替換的三張臉、髮髻和大盾。 貼圖不另存, 直接指到 ../textures/ 裡原本那一份。

LOD1: 中距離 (約原面數的 1/5)   LOD2: 遠一點 (約 1/16)   LOD3: 遠景、大部隊 (約 1/60; 甲片只剩正反兩面)
做法: 1. 把匯入時沿 UV 接縫裂開的頂點焊回去   2. 拿掉比門檻小的獨立零件 (編繩、鉚釘、縫線; 它們的陰影本來就烘在底下那片的貼圖上)
      3. Decimate (collapse) 減面, UV 與權重跟著內插; 每片甲片至少留一個薄盒子; 減完量誤差, 太大就多留一些面重減   4. 依面夾角重新標硬邊
"""
import bpy, bmesh, sys, os, json, math, shutil, tempfile
import numpy as np
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
LODS = {1: dict(ratio=0.17, small=0.012), 2: dict(ratio=0.045, small=0.040), 3: dict(ratio=0.012, small=0.060, flat=True, imin=2, thin=0.10, ofloor=120)}
# 減面後的形狀最多可以離原來的表面多遠 (公尺, 98% 的點); 超過就多留一些面重減, 免得臉、裙襬、護頰塌掉
LIMIT = {1: 0.004, 2: 0.008, 3: 0.014}
STRICT = {('Head_',): {1: 0.001, 2: 0.002, 3: 0.005},                                                  # 臉歪一點就不像人
          ('JijiLanTails', 'JiangTails', 'JijiPlume', 'ChuPlume', 'Plume', 'JijiLanSkirt', 'JijiLanFlap', 'JijiLanSash', 'ChuSash'): {1: 0.002, 2: 0.004, 3: 0.007}}      # 薄片和帶子, 差一點就斷開
# 戰車是幾百根獨立的木條和藤條拼成的, 用人物那套會減成碎片: 每根至少留一個盒子, 不做薄板化
OVERRIDE = {'chariot': {1: dict(ratio=0.30, small=0.010, top=0.008),                                              # 戰車: 車輿的藤條各自減面, 不然整條塌掉
                       2: dict(ratio=0.13, small=0.030, per_island=(('Box',), 0.10, 26)),
                       3: dict(ratio=0.05, small=0.060, imin=10, ofloor=120, per_island=(('Box',), 0.04, 12))}}
DEFAULT = ['wei_wuzu', 'ji_bing', 'che_bing', 'nu_bing', 'gong_bing', 'chang_ji', 'dun_bing', 'qin_ruishi', 'zhong_qibing', 'zhao_qishe', 'qi_jiji', 'chu_xijia', 'qi_jiji_lan', 'han_jinnu', 'yan_beiqi', 'zhu_jiang', 'jiang_qibing', 'qin_ruishi_hei', 'horse', 'horse_armored', 'horse_riding', 'horse_yan', 'chariot',
           *('heads/head_' + t for t in 'abcdefgh'), 'parts/hair_topknot', 'weapons/shield']
KEEP_SMALL = ('Head_', 'Hand', 'Fingers', 'Thumb', 'Foot', 'Plume', 'JijiPlume', 'JijiLanTails', 'ChuPlume', 'ChuAntlers', 'JiangTails', 'JiangCrest', 'WeiqiTassel', 'Stirrup')     # 眼球、手指等小零件要留著的物件
KEEP_THIN = ('Head_', 'Hair', 'Mane', 'Tail', 'Plume', 'JijiPlume', 'JijiBow', 'JijiLanTails', 'JijiLanHair', 'JiangTails', 'JiangCrest', 'WeiqiTassel', 'RuishiHair', 'YanCap', 'YanFur', 'ChuPlume', 'ChuAntlers', 'Pole', 'Axle', 'Wheel', 'Box')                  # 一束束的毛髮不算細繩


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def decimate(o, ratio):
    md = o.modifiers.new('Dec', 'DECIMATE')
    md.ratio = ratio
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
        bpy.ops.object.modifier_move_to_index(modifier='Dec', index=0)
        bpy.ops.object.modifier_apply(modifier='Dec')


def surface(me, n=1200):
    """在表面按面積均勻取點"""
    me.calc_loop_triangles()
    v, t = np.empty(len(me.vertices) * 3), np.empty(len(me.loop_triangles) * 3, int)
    me.vertices.foreach_get('co', v)
    me.loop_triangles.foreach_get('vertices', t)
    v, t = v.reshape(-1, 3), t.reshape(-1, 3)
    a, b, c = v[t[:, 0]], v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]
    area, r = np.linalg.norm(np.cross(b, c), axis=1), np.random.default_rng(1)
    i, u, w = r.choice(len(t), n, p=area / area.sum()), r.random((n, 1)), r.random((n, 1))
    u, w = np.where(u + w > 1, 1 - u, u), np.where(u + w > 1, 1 - w, w)
    return a[i] + b[i] * u + c[i] * w


def fit(o, ratio, level, top=None):
    """減面, 減完當場量誤差; 太大就放寬面數, 從原來的網格重減一次"""
    top = top or next((v for k, v in STRICT.items() if o.name.startswith(k)), LIMIT)[level]
    raw = o.data.copy()
    pts = surface(raw)
    while True:
        decimate(o, ratio)
        if ratio >= 0.95:
            break
        t = BVHTree.FromPolygons([v.co for v in o.data.vertices], [p.vertices for p in o.data.polygons])
        far = [t.find_nearest(p)[3] for p in pts]
        if None not in far and np.percentile(far, 98) <= top:
            break
        spent, o.data = o.data, raw.copy()
        bpy.data.meshes.remove(spent)
        ratio = min(ratio * 1.5, 0.95)
    bpy.data.meshes.remove(raw)


def decimate_islands(o, ratio, imin):
    """每個獨立零件各自減面, 每件至少留 imin 面。整個物件一起減面時, 又細又長的零件 (戰車的藤條) 會整條塌掉;
    分開減就每條都還在, 只是變成幾節的扁條"""
    vl = bpy.context.view_layer
    for x in bpy.data.objects:
        x.select_set(False)
    o.select_set(True)
    vl.objects.active = o
    before = set(bpy.data.objects)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.separate(type='LOOSE')
    bpy.ops.object.mode_set(mode='OBJECT')
    parts = [o] + [x for x in bpy.data.objects if x not in before]
    for x in parts:
        r = max(ratio, imin / max(tris(x), 1))
        if r < 0.95:
            decimate(x, r)
    for x in bpy.data.objects:
        x.select_set(x in parts)
    vl.objects.active = o
    bpy.ops.object.join()


def drop_strands(bm):
    bm.verts.ensure_lookup_table()
    seen, kill = set(), []
    for v0 in bm.verts:
        if v0.index in seen:
            continue
        comp, stack = [], [v0]
        seen.add(v0.index)
        while stack:
            v = stack.pop()
            comp.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w.index not in seen:
                    seen.add(w.index)
                    stack.append(w)
        if len(comp) <= 16:
            kill += comp
    bmesh.ops.delete(bm, geom=kill, context='VERTS')


def simplify(o, level, ratio, small, flat=False, imin=14, thin=0.0, ofloor=160, per_island=None, top=None):
    """per_island = (物件名稱開頭, 減面比例, 每件最少面數): 這些物件改成每個獨立零件各自減面"""
    me = o.data
    if 'custom_normal' in me.attributes:
        me.attributes.remove(me.attributes['custom_normal'])
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    kept = 1
    if o.name.startswith('Head_'):                                 # 鬍鬚的毛束 (每根十來個面) 拿掉, 留底下那層
        drop_strands(bm)
    if small > 0 and not o.name.startswith(KEEP_SMALL):
        bm.verts.ensure_lookup_table()
        seen, kill, kept, flat_kill = set(), [], 0, []
        for v0 in bm.verts:
            if v0.index in seen:
                continue
            comp, stack = [], [v0]
            seen.add(v0.index)
            while stack:
                v = stack.pop()
                comp.append(v)
                for e in v.link_edges:
                    w = e.other_vert(v)
                    if w.index not in seen:
                        seen.add(w.index)
                        stack.append(w)
            lo = [min(v.co[k] for v in comp) for k in range(3)]
            hi = [max(v.co[k] for v in comp) for k in range(3)]
            diag = math.dist(lo, hi)
            if diag < small:
                kill += comp
                continue
            if thin and not o.name.startswith(KEEP_THIN):          # 細繩、箭桿這類又細又長的: 面積相對於長度很小
                if sum(f.calc_area() for f in {f for v in comp for f in v.link_faces}) < thin * diag * diag:
                    kill += comp
                    continue
            kept += 1
            if flat and math.dist(lo, hi) < 0.16:                  # 甲片 (薄板): 只留正反兩面, 側邊和倒角都拿掉
                faces = list({f for v in comp for f in v.link_faces})
                if len(faces) >= 12:
                    n = max(faces, key=lambda f: f.calc_area()).normal
                    side = [f for f in faces if abs(f.normal.dot(n)) < 0.9]
                    if sum(f.calc_area() for f in side) < 0.4 * sum(f.calc_area() for f in faces):
                        flat_kill += side
                        kept += 1
        if kept:                                                   # 整個物件都是小零件就不動它
            bmesh.ops.delete(bm, geom=kill, context='VERTS')
            if flat_kill:
                bmesh.ops.delete(bm, geom=[f for f in flat_kill if f.is_valid], context='FACES')
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = not (len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(38))
    bm.to_mesh(me)
    bm.free()
    n = tris(o)
    if per_island and o.name.startswith(per_island[0]) and kept > 1:
        decimate_islands(o, per_island[1], per_island[2])
    else:
        ratio = max(ratio, imin * kept / max(n, 1), ofloor / max(n, 1))   # 每個獨立零件 (甲片) 至少留一個薄盒子的面數、每個物件至少留 ofloor 面, 再少就會塌成碎片
        if ratio < 0.95:
            fit(o, ratio, level, top)
    for p in o.data.polygons:
        p.use_smooth = True


def make(src, level):
    name = os.path.splitext(os.path.basename(src))[0]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    before = sum(tris(o) for o in meshes)
    for o in meshes:
        o.hide_viewport = o.hide_render = False
        bpy.context.view_layer.objects.active = o
        simplify(o, level, **OVERRIDE.get(name, LODS)[level])
    after = sum(tris(o) for o in meshes)
    if os.environ.get('VERBOSE'):
        print(sorted(((tris(o), o.name) for o in meshes), reverse=True)[:14])
    out = os.path.join(HERE, 'lod')
    os.makedirs(out, exist_ok=True)
    tmp = tempfile.mkdtemp()
    base = f'{name}_lod{level}'
    bpy.ops.object.select_all(action='SELECT')
    has_anim = bool(bpy.data.actions)
    bpy.ops.export_scene.gltf(filepath=os.path.join(tmp, base + '.gltf'), export_format='GLTF_SEPARATE', export_texture_dir='textures',
                              use_selection=True, export_animations=has_anim, export_animation_mode='ACTIONS', export_yup=True,
                              export_image_format='JPEG', export_jpeg_quality=88)
    j = json.load(open(os.path.join(tmp, base + '.gltf')))
    for im in j.get('images', []):                                 # 貼圖用原本那一份, 不存重新壓過的
        stem = os.path.splitext(os.path.basename(im['uri']))[0]
        assert os.path.exists(os.path.join(HERE, 'textures', stem + '.jpg')), stem
        im['uri'] = '../textures/' + stem + '.jpg'
    json.dump(j, open(os.path.join(out, base + '.gltf'), 'w'), separators=(',', ':'))
    shutil.copy(os.path.join(tmp, base + '.bin'), os.path.join(out, base + '.bin'))
    shutil.rmtree(tmp)
    print(f'{base}: {before} -> {after} tris, actions {len(j.get("animations", []))}', flush=True)


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if a.endswith(('.gltf', '.glb'))]
    for src in args or [n + '.gltf' for n in DEFAULT]:
        for level in [int(x) for x in os.environ.get('LEVELS', '1,2,3').split(',')]:
            make(os.path.join(HERE, src), level)
