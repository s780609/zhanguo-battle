"""把 organic/*.npz 直接算成預覽圖 (檢查雕塑用)。 用法: python preview_organic.py head,hair front|side|q [dist]"""
import bpy, sys, os
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
names = sys.argv[1].split(',')
views = sys.argv[2].split(',')
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
lo, hi = np.full(3, 1e9), np.full(3, -1e9)
for n in names:
    d = np.load(os.path.join(HERE, 'organic', n + '.npz'))
    me = bpy.data.meshes.new(n)
    me.from_pydata(d['v'].tolist(), [], d['f'].tolist())
    for p in me.polygons:
        p.use_smooth = True
    m = bpy.data.materials.new(n)
    m.use_nodes = True
    b = next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED')
    b.inputs['Roughness'].default_value = 0.55
    if 'col' in d:
        a = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
        a.data.foreach_set('color', np.c_[d['col'], np.ones(len(d['v']))].ravel())
        cn = m.node_tree.nodes.new('ShaderNodeVertexColor')
        cn.layer_name = 'Col'
        m.node_tree.links.new(cn.outputs[0], b.inputs['Base Color'])
    else:
        b.inputs['Base Color'].default_value = (0.03, 0.025, 0.02, 1) if n == 'hair' else (0.2, 0.1, 0.05, 1)
    me.materials.append(m)
    sc.collection.objects.link(bpy.data.objects.new(n, me))
    lo, hi = np.minimum(lo, d['v'].min(0)), np.maximum(hi, d['v'].max(0))
c = Vector(((lo + hi) / 2).tolist())
size = float((hi - lo).max())
sc.render.engine = 'CYCLES'
sc.cycles.samples = 32
sc.cycles.use_denoising = True
sc.render.resolution_x = sc.render.resolution_y = int(os.environ.get('RES', '700'))
w = bpy.data.worlds.new('W')
w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.5, 0.5, 1)
w.node_tree.nodes['Background'].inputs[1].default_value = 0.35
sc.world = w
cam = bpy.data.objects.new('C', bpy.data.cameras.new('C'))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = size * 1.15
sc.collection.objects.link(cam)
sc.camera = cam
sun = bpy.data.objects.new('S', bpy.data.lights.new('S', 'SUN'))
sun.data.energy = 3.5
sun.data.angle = 0.2
sc.collection.objects.link(sun)
DIRS = {'front': (0, -1, 0), 'side': (1, 0, 0), 'q': (0.6, -1, 0.15), 'top': (0, -0.01, 1), 'bottom': (0, -0.01, -1),
        'back': (0, 1, 0), 'low': (0.5, -1, -0.5)}
for vname in views:
    dv = Vector(DIRS[vname]).normalized()
    cam.location = c + dv * 3
    cam.rotation_euler = (-dv).to_track_quat('-Z', 'Y').to_euler()
    ld = (dv + Vector((-0.5, -0.2, 0.7))).normalized()
    sun.rotation_euler = ld.to_track_quat('Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(HERE, 'renders', f"org_{'_'.join(names)}_{vname}.png")
    bpy.ops.render.render(write_still=True)
