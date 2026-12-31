"""由匯出的 .gltf 產生低面數版本 (LOD): 去掉細小的零件、減面, 骨架、蒙皮、動作、UV 和貼圖都沿用原檔。
用法:  python make_lod.py nu_bing.gltf horse.gltf ...     ->  lod/nu_bing_lod1.gltf、lod/nu_bing_lod2.gltf (+ .bin)
       不給檔名 = 所有人物和馬, 加上可替換的三張臉、髮髻和大盾。 貼圖不另存, 直接指到 ../textures/ 裡原本那一份。

LOD1: 中距離 (約原面數的 1/5)   LOD2: 遠一點 (約 1/16)   LOD3: 遠景、大部隊 (約 1/60; 甲片只剩正反兩面)
做法: 1. 把匯入時沿 UV 接縫裂開的頂點焊回去   2. 拿掉比門檻小的獨立零件 (編繩、鉚釘、縫線; 它們的陰影本來就烘在底下那片的貼圖上)
      3. Decimate (collapse) 減面, UV 與權重跟著內插; 每片甲片至少留一個薄盒子   4. 依面夾角重新標硬邊
"""
import bpy, bmesh, sys, os, json, math, shutil, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
LODS = {1: dict(ratio=0.17, small=0.012), 2: dict(ratio=0.045, small=0.040), 3: dict(ratio=0.012, small=0.060, flat=True, imin=2, thin=0.10, ofloor=120)}
# 戰車是幾百根獨立的木條和藤條拼成的, 用人物那套會減成碎片: 每根至少留一個盒子, 不做薄板化
OVERRIDE = {'chariot': {1: dict(ratio=0.30, small=0.010), 2: dict(ratio=0.13, small=0.030), 3: dict(ratio=0.05, small=0.060, imin=10, ofloor=120)}}
DEFAULT = ['wei_wuzu', 'ji_bing', 'che_bing', 'nu_bing', 'gong_bing', 'chang_ji', 'dun_bing', 'qin_ruishi', 'zhong_qibing', 'zhao_qishe', 'qi_jiji', 'horse', 'horse_armored', 'horse_riding', 'chariot',
           'heads/head_a', 'heads/head_b', 'heads/head_c', 'parts/hair_topknot', 'weapons/shield']
KEEP_SMALL = ('Head_', 'Hand', 'Fingers', 'Thumb', 'Foot', 'Plume', 'JijiPlume')     # 眼球、手指等小零件要留著的物件
KEEP_THIN = ('Head_', 'Hair', 'Mane', 'Tail', 'Plume', 'JijiPlume', 'JijiBow', 'Pole', 'Axle', 'Wheel', 'Box')                  # 一束束的毛髮不算細繩


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def simplify(o, ratio, small, flat=False, imin=14, thin=0.0, ofloor=160):
    me = o.data
    if 'custom_normal' in me.attributes:
        me.attributes.remove(me.attributes['custom_normal'])
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    kept = 1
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
    ratio = max(ratio, imin * kept / max(n, 1), ofloor / max(n, 1))   # 每個獨立零件 (甲片) 至少留一個薄盒子的面數、每個物件至少留 ofloor 面, 再少就會塌成碎片
    if ratio < 0.95:
        md = o.modifiers.new('Dec', 'DECIMATE')
        md.ratio = ratio
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
            bpy.ops.object.modifier_move_to_index(modifier='Dec', index=0)
            bpy.ops.object.modifier_apply(modifier='Dec')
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
        simplify(o, **OVERRIDE.get(name, LODS)[level])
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
