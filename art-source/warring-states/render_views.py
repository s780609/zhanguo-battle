"""算出三視圖 / 姿勢預覽圖。 用法: python render_views.py [action] [frame] [tag] [views]
環境變數: BLEND=檔名 (預設 wei_wuzu.blend), GLB=1 改算 wei_wuzu.gltf (或給檔名), CLAY=1 素色, RES 寬度, SPP 取樣數, ORTHO 正交視野(公尺), CZ/CX/CY 視野中心, HIDE 以逗號分隔要隱藏的物件, FACE=A/B/C 選臉, CLOSE=1 頭部特寫"""
import bpy, sys, os
from math import radians
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
args = [a for a in sys.argv[1:] if not a.startswith('-')]
action = args[0] if len(args) > 0 else 'Stand_Ready'
frame = int(args[1]) if len(args) > 1 else 1
tag = args[2] if len(args) > 2 else action
views = args[3].split(',') if len(args) > 3 else ['front', 'side', 'back']
RES = int(os.environ.get('RES', '900'))
SPP = int(os.environ.get('SPP', '48'))

if os.environ.get('GLB'):                       # 檢查匯出的 GLB (烘好的貼圖) 而不是 .blend
    bpy.ops.wm.read_factory_settings(use_empty=True)
    g = os.environ['GLB']
    bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, 'wei_wuzu.gltf' if g == '1' else g))
else:
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, os.environ.get('BLEND', 'wei_wuzu.blend')))
scene = bpy.context.scene
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
FACES = ['']
ASIS = bool(os.environ.get('ASIS'))            # ASIS=1: 檔案裡的姿勢和顯示狀態原樣照算 (組合場景用)
if not ASIS:
    arm.hide_render = True
    import json
    _uf = json.load(open(os.path.join(HERE, 'faces.json')))                    # FACE=A..H 選一張臉; 預設是該兵種在 faces.json 的第一張
    _un = os.path.basename(os.environ.get('GLB', '')).replace('_full_', '').split('.')[0] or os.environ.get('ONLY', ':').split(':')[1] or os.environ.get('BLEND', 'wei_wuzu').split('.')[0]
    FACES = (os.environ.get('FACE') or _uf.get(_un, 'A')[0]).split(',')            # FACE=G,A,D 一次算好幾張臉, 檔名多一段臉的字母
    if os.environ.get('ONLY'):                      # ONLY=清單.json:兵種 —— 只顯示該兵種的零件 (臉另由 FACE 決定)
        import json
        _f, _u = os.environ['ONLY'].split(':')
        _keep = set(json.load(open(os.path.join(HERE, _f)))[_u])
        for o in bpy.data.objects:
            if o.type == 'MESH' and not o.name.startswith('Head_'):
                o.hide_render = o.name not in _keep
    for n in os.environ.get('HIDE', '').split(','):
        if n in bpy.data.objects:
            bpy.data.objects[n].hide_render = True
    act = bpy.data.actions[action]
    arm.animation_data.action = act
    try:
        if arm.animation_data.action_slot is None and act.slots:
            arm.animation_data.action_slot = act.slots[0]
    except Exception as e:
        print('slot', e)
scene.frame_set(frame)

scene.render.engine = 'CYCLES'
if os.environ.get('CLAY'):                      # 只看形體和姿勢: 全部換成素色, 算得快
    clay = bpy.data.materials.new('Clay')
    clay.use_nodes = True
    next(n for n in clay.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.5, 0.45, 0.4, 1)
    bpy.context.view_layer.material_override = clay
scene.cycles.samples = SPP
scene.cycles.use_denoising = True
scene.cycles.device = 'CPU'
scene.render.resolution_x = RES
scene.render.resolution_y = int(RES * float(os.environ.get('ASPECT', '1.25')))
scene.view_settings.view_transform = 'AgX'
try:
    scene.view_settings.look = 'AgX - Medium High Contrast'
except Exception:
    pass

BG = (0.42, 0.40, 0.35)
scene.view_settings.exposure = float(os.environ.get('EXPOSURE', '0.0'))
# 環境光: 鏡頭直接看到的是純色背景; 打光與金屬反射用上亮下暗的漸層天空
world = bpy.data.worlds.new('W')
world.use_nodes = True
nt = world.node_tree
bg = nt.nodes.get('Background')
tc = nt.nodes.new('ShaderNodeTexCoord')
sx = nt.nodes.new('ShaderNodeSeparateXYZ')
ramp = nt.nodes.new('ShaderNodeValToRGB')
mr = nt.nodes.new('ShaderNodeMapRange')
mr.inputs[1].default_value, mr.inputs[2].default_value = -1.0, 1.0
nt.links.new(tc.outputs['Generated'], sx.inputs[0])
nt.links.new(sx.outputs['Z'], mr.inputs[0])
nt.links.new(mr.outputs[0], ramp.inputs[0])
e = ramp.color_ramp.elements
e[0].position, e[0].color = 0.0, (0.05, 0.04, 0.03, 1)
e[1].position, e[1].color = 1.0, (0.55, 0.62, 0.75, 1)
for pos, c in ((0.46, (0.10, 0.08, 0.06, 1)), (0.54, (0.85, 0.80, 0.72, 1)), (0.75, (0.45, 0.52, 0.65, 1))):
    el = ramp.color_ramp.elements.new(pos)
    el.color = c
lp = nt.nodes.new('ShaderNodeLightPath')
mix = nt.nodes.new('ShaderNodeMix')
mix.data_type = 'RGBA'
nt.links.new(lp.outputs['Is Camera Ray'], mix.inputs[0])
nt.links.new(ramp.outputs[0], mix.inputs[6])
mix.inputs[7].default_value = (*BG, 1)
nt.links.new(mix.outputs[2], bg.inputs[0])
bg.inputs[1].default_value = 0.7
scene.world = world

# 地面 (接陰影, 顏色同背景)
me = bpy.data.meshes.new('Floor')
me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [], [(0, 1, 2, 3)])
fm = bpy.data.materials.new('Floor')
fm.use_nodes = True
fb = next(n for n in fm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
fb.inputs['Base Color'].default_value = (*BG, 1)
fb.inputs['Roughness'].default_value = 1.0
me.materials.append(fm)
scene.collection.objects.link(bpy.data.objects.new('Floor', me))

cam_d = bpy.data.cameras.new('Cam')
cam_d.type = 'ORTHO'
cam_d.ortho_scale = float(os.environ.get('ORTHO', '2.45'))
cam = bpy.data.objects.new('Cam', cam_d)
scene.collection.objects.link(cam)
scene.camera = cam


def light(name, kind, energy, **kw):
    d = bpy.data.lights.new(name, kind)
    d.energy = energy
    for k, v in kw.items():
        setattr(d, k, v)
    o = bpy.data.objects.new(name, d)
    scene.collection.objects.link(o)
    return o


key = light('Key', 'SUN', 3.0, angle=radians(6))
rim = light('Rim', 'SUN', 1.2, angle=radians(20))

CZ = float(os.environ.get('CZ', '1.0'))
CX = float(os.environ.get('CX', '0.0'))
if os.environ.get('CLOSE'):
    cam_d.ortho_scale, CZ = 0.55, 1.60
VIEWS = {  # 相機方向 (從主體指向相機)
    'front': (0, -1, 0.0), 'side': (1, 0, 0), 'back': (0, 1, 0), 'right': (-1, 0, 0),
    'q': (0.55, -1, 0.12), 'qr': (-0.55, -1, 0.12), 'qb': (0.6, 1, 0.15),
}
os.makedirs(os.path.join(HERE, 'renders'), exist_ok=True)
for fc, v in [(a, b) for a in FACES for b in views]:
    for o in bpy.data.objects:
        if fc and o.name.startswith('Head_'):
            o.hide_render = o.name != 'Head_' + fc
    d = Vector(VIEWS[v]).normalized()
    target = Vector((CX, float(os.environ.get('CY', '0.0')), CZ))
    cam.location = target + d * 14
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    side = Vector((0, 0, 1)).cross(d).normalized()
    kd = (d * 0.6 - side * 0.8 + Vector((0, 0, 0.85))).normalized()       # 主光: 相機左上方
    rd = (-d * 0.8 + side * 0.7 + Vector((0, 0, 0.5))).normalized()         # 輪廓光: 後方
    key.rotation_euler = kd.to_track_quat('Z', 'Y').to_euler()
    rim.rotation_euler = rd.to_track_quat('Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(HERE, 'renders', '_'.join([tag] + [fc] * (len(FACES) > 1) + [v]) + '.png')
    bpy.ops.render.render(write_still=True)
    print('rendered', scene.render.filepath)
