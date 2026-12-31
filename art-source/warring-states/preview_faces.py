"""把 organic/ 裡的臉排成一列快速預覽 (不必跑整個兵種)。用法: python preview_faces.py 輸出.png [臉, 如 abcdefgh] [轉角]; 環境變數 CLAY=1 只看形狀"""
import sys, os
import numpy as np, bpy
from mathutils import Vector
from dims import *
HERE = os.path.dirname(os.path.abspath(__file__))
out, tags, yaw = sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else 'abcdefgh', float(sys.argv[3]) if len(sys.argv) > 3 else 0
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def mat(name, col, rough=0.5, img=None, vcol=False):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
    if vcol and not os.environ.get('CLAY'):
        a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = 'col'
        u = nt.nodes.new('ShaderNodeAttribute'); u.attribute_name = 'fuv'
        x = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(u.outputs['Vector'], x.inputs[0])
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(img); t.extension = 'EXTEND'
        nt.links.new(u.outputs['Vector'], t.inputs['Vector'])
        mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'
        nt.links.new(x.outputs[2], mx.inputs[0]); nt.links.new(a.outputs[0], mx.inputs[6]); nt.links.new(t.outputs[0], mx.inputs[7])
        nt.links.new(mx.outputs[2], b.inputs['Base Color'])
    return m


def obj(name, v, f, m, M, col=None, fuv=None):
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(v).tolist(), [], np.asarray(f).tolist()); me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = True
    if col is not None:
        a = me.attributes.new('col', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.c_[col * np.array([0.84, 0.76, 0.70]), np.ones(len(col))].astype(np.float32).ravel())
        a = me.attributes.new('fuv', 'FLOAT_VECTOR', 'POINT'); a.data.foreach_set('vector', np.asarray(fuv, dtype=np.float32).ravel())
    o = bpy.data.objects.new(name, me); o.matrix_world = M; sc.collection.objects.link(o)
    return o


from mathutils import Matrix
white, iris, pupil = mat('w', (0.62, 0.57, 0.52), 0.25), mat('i', (0.045, 0.022, 0.012), 0.15), mat('p', (0.004, 0.004, 0.004), 0.1)
hair, grey = mat('h', (0.014, 0.011, 0.009), 0.5), mat('g', (0.16, 0.15, 0.14), 0.5)
W = 0.215
for i, t in enumerate(tags):
    hd = np.load(f'{HERE}/organic/head_{t}.npz')
    c = Vector(HEAD_C)
    M = Matrix.Translation((i * W, 0, 0)) @ Matrix.Translation(c) @ Matrix.Rotation(np.radians(yaw), 4, 'Z') @ Matrix.Translation(-c)
    obj('h' + t, hd['v'], hd['f'], mat('s' + t, (0.45, 0.33, 0.26), 0.5, f'{HERE}/organic/{hd["tex"]}', True), M, hd['col'], hd['fuv'])
    p = f'{HERE}/organic/hair_{t}.npz'
    if os.path.exists(p):
        h = np.load(p); m = grey if t == 'e' else hair
        if 'v' in h:
            obj('u' + t, h['v'], h['f'], m, M)
        if 'sv' in h:
            obj('b' + t, h['sv'], h['sf'], m, M)
    ex, ey, ez = (float(x) for x in hd['eye'])
    for s in (1, -1):
        for r, mm, dy in ((EYE_R, white, 0), (0.0066, iris, -0.0108), (0.0029, pupil, -0.0122)):
            bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=r * HEAD_S if mm is white else HEAD_S * r)
            o = bpy.context.object; o.data.materials.append(mm)
            for q in o.data.polygons: q.use_smooth = True
            sy = 1 if mm is white else 0.31
            o.matrix_world = M @ Matrix.Translation(c + Vector((s * ex, ey + dy, ez)) * HEAD_S) @ Matrix.Diagonal((1, sy, 1, 1))
n = len(tags)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = n * W; cam.location = ((n - 1) * W / 2, -3, HEAD_C[2] - 0.022); cam.rotation_euler = (np.pi / 2, 0, 0)
for loc, e, sz in (((-1.5, -3, 3.2), 95, 1.5), ((3.5, -3, 2.2), 38, 2.0)):
    l = bpy.data.objects.new('l', bpy.data.lights.new('l', 'AREA')); l.data.energy = e * 1.6; l.data.size = sz; l.location = loc
    l.rotation_euler = (Vector(((n - 1) * W / 2, 0, 1.6)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(l)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.5, 0.5, 0.52, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.7
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = int(os.environ.get('SPP', '16')); sc.cycles.use_denoising = False
sc.view_settings.view_transform = 'AgX'
sc.render.resolution_x, sc.render.resolution_y = int(os.environ.get("PX", "250")) * n, int(int(os.environ.get("PX", "250")) * 1.36)
sc.render.filepath = os.path.abspath(out); bpy.ops.render.render(write_still=True)
