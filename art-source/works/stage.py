"""搭景用的工具：把遊戲裡的模型放進 Blender、地面、樹、光線、算圖。

模型由 `dotnet run -c Release --project tools/cards -- --props 資料夾` 倒出來，這裡只擺，不另外做。
座標照 Blender：z 向上、單位公尺。模型放進來時自己的 y 變成 z，正面（士兵和攻城零件的 +x）朝 +x，再照 turn（度，逆時針）轉。
"""
import math
import os
import random

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.join(HERE, '../..')
PROPS = os.environ.get('PROPS', os.path.join(HERE, 'props'))
KM = 9.0                                                     # 大地圖模型的屋子一單位約這麼多公尺


def linear(c):
    c = np.asarray(c, np.float32)
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


class Stage:
    """一個景。"""

    def __init__(self, seed=1, name=''):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.rnd = random.Random(seed)
        self.seed, self.name = seed, name
        self.smoke = []                                      # 冒煙的地方：(x, y, z, 多大)，上色時才畫
        self.mood = {}
        self.meshes, self.mats = {}, {}
        self.scene = bpy.context.scene

    # ---- 材質 ----

    def _image(self, name, path, wide, high, bands, colour=True):
        if name in bpy.data.images:
            return bpy.data.images[name]
        raw = np.frombuffer(open(path, 'rb').read(), np.uint8).reshape(high, wide, bands) / 255
        px = np.ones((high, wide, 4), np.float32)
        px[..., :bands] = raw
        img = bpy.data.images.new(name, wide, high, alpha=True, float_buffer=False, is_data=not colour)
        img.pixels.foreach_set(px.ravel())
        img.pack()
        return img

    def material(self, kind):
        """paint：頂點色；skin：大地圖的圖集；leaf：樹；glow：爐火。"""
        if kind in self.mats:
            return self.mats[kind]
        m = self.mats[kind] = bpy.data.materials.new(kind)
        m.use_nodes = True
        t = m.node_tree
        n, link = t.nodes, t.links.new
        b = n['Principled BSDF']
        b.inputs['Roughness'].default_value = .85
        b.inputs['Specular IOR Level'].default_value = .25
        col = n.new('ShaderNodeVertexColor')
        col.layer_name = 'Col'
        out = col.outputs[0]
        if kind == 'paint':
            # 沒有貼圖的模型：加一點深淺不勻和細的凹凸，近看才有木頭、泥土的感覺
            at = n.new('ShaderNodeTexCoord')
            blot = n.new('ShaderNodeTexNoise'); blot.inputs['Scale'].default_value = 1.1; blot.inputs['Detail'].default_value = 8
            ramp = n.new('ShaderNodeMapRange'); ramp.inputs[1].default_value, ramp.inputs[2].default_value, ramp.inputs[3].default_value, ramp.inputs[4].default_value = .3, .7, .72, 1.22
            mix = n.new('ShaderNodeVectorMath'); mix.operation = 'SCALE'
            link(at.outputs['Object'], blot.inputs['Vector']); link(blot.outputs[0], ramp.inputs[0]); link(out, mix.inputs[0]); link(ramp.outputs[0], mix.inputs['Scale'])
            fine = n.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value = 9; fine.inputs['Detail'].default_value = 6
            bump = n.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = .35; bump.inputs['Distance'].default_value = .05
            link(at.outputs['Object'], fine.inputs['Vector']); link(fine.outputs[0], bump.inputs['Height']); link(bump.outputs[0], b.inputs['Normal'])
            out = mix.outputs[0]
        elif kind in ('skin', 'leaf', 'glow'):
            art = os.path.join(REPO, 'Assets/Resources/Art')
            tex = n.new('ShaderNodeTexImage')
            uv = n.new('ShaderNodeUVMap'); uv.uv_map = 'uv'
            link(uv.outputs[0], tex.inputs[0])
            if kind == 'leaf':
                tex.image = self._image('leaf', os.path.join(REPO, 'art-source/realm/trees/realmtreeatlas.bytes'), 1024, 1024, 4)
                link(tex.outputs[1], b.inputs['Alpha'])
            else:
                tex.image = self._image('skin', os.path.join(art, 'realmatlas.bytes'), 1024, 2048, 3)
                bumps = n.new('ShaderNodeTexImage'); bumps.image = self._image('bumps', os.path.join(art, 'realmatlasnormal.bytes'), 1024, 2048, 3, False)
                norm = n.new('ShaderNodeNormalMap'); norm.uv_map = 'uv'; norm.inputs[0].default_value = .8
                link(uv.outputs[0], bumps.inputs[0]); link(bumps.outputs[0], norm.inputs[1]); link(norm.outputs[0], b.inputs['Normal'])
            mix = n.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = 1
            link(tex.outputs[0], mix.inputs[6]); link(out, mix.inputs[7])
            out = mix.outputs[2]
            if kind == 'glow':
                b.inputs['Emission Color'].default_value = (1, .32, .05, 1)
                b.inputs['Emission Strength'].default_value = 9
        link(out, b.inputs['Base Color'])
        return m

    def plain(self, name, colour, rough=.9, metal=0.0, emit=0.0, bump=0.0, scale=4.0, vary=.25):
        """一種顏色的材質，colour 是 0xRRGGBB。"""
        if name in self.mats:
            return self.mats[name]
        m = self.mats[name] = bpy.data.materials.new(name)
        m.use_nodes = True
        n, link = m.node_tree.nodes, m.node_tree.links.new
        b = n['Principled BSDF']
        c = [float(linear((colour >> k & 255) / 255)) for k in (16, 8, 0)]
        b.inputs['Roughness'].default_value, b.inputs['Metallic'].default_value = rough, metal
        if emit:
            b.inputs['Emission Color'].default_value = (*c, 1)
            b.inputs['Emission Strength'].default_value = emit
        at = n.new('ShaderNodeTexCoord')
        noise = n.new('ShaderNodeTexNoise'); noise.inputs['Scale'].default_value = scale; noise.inputs['Detail'].default_value = 8
        ramp = n.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = .3, .7
        ramp.color_ramp.elements[0].color = (*[v * (1 - vary) for v in c], 1)
        ramp.color_ramp.elements[1].color = (*[min(1, v * (1 + vary)) for v in c], 1)
        link(at.outputs['Object'], noise.inputs['Vector']); link(noise.outputs[0], ramp.inputs[0]); link(ramp.outputs[0], b.inputs['Base Color'])
        if bump:
            bu = n.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = bump; bu.inputs['Distance'].default_value = .1
            link(noise.outputs[0], bu.inputs['Height']); link(bu.outputs[0], b.inputs['Normal'])
        return m

    # ---- 模型 ----

    def mesh(self, name, tint=None):
        """讀一個倒出來的模型。tint 把整個模型乘上一個顏色。"""
        key = (name, tint)
        if key in self.meshes:
            return self.meshes[key]
        raw = np.fromfile(os.path.join(PROPS, name + '.mesh'), np.float32, offset=4).reshape(-1, 13)
        realm = name.startswith('realm')
        flat = lambda a: np.stack((a[:, 0], a[:, 2] if realm else -a[:, 2], a[:, 1]), 1)
        p, nor, kind = flat(raw[:, 0:3]), flat(raw[:, 3:6]), raw[:, 11]
        if realm:                                            # 鏡射過，三角形要倒著繞
            order = np.arange(len(p)).reshape(-1, 3)[:, ::-1].ravel()
            raw, p, nor, kind = raw[order], p[order], nor[order], kind[order]
        m = bpy.data.meshes.new(name)
        n = len(p)
        m.vertices.add(n); m.vertices.foreach_set('co', p.astype(np.float32).ravel())
        m.loops.add(n); m.loops.foreach_set('vertex_index', np.arange(n, dtype=np.int32))
        m.polygons.add(n // 3); m.polygons.foreach_set('loop_start', np.arange(0, n, 3, dtype=np.int32))
        c = np.ones((n, 4), np.float32); c[:, :3] = linear(raw[:, 6:9])
        if tint is not None:
            c[:, :3] *= np.array(tint, np.float32)
        m.attributes.new('Col', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', c.ravel())
        uv = raw[:, 9:11].copy()
        m.uv_layers.new(name='uv').data.foreach_set('uv', uv.astype(np.float32).ravel())
        names = ['leaf'] if 'tree' in name else ['skin', 'glow'] if realm else ['paint']
        for k in names:
            m.materials.append(self.material(k))
        if len(names) > 1:
            m.polygons.foreach_set('material_index', (np.abs(kind[::3] - 2) < .1).astype(np.int32))
        m.update()
        nor = nor / np.maximum(np.linalg.norm(nor, axis=1, keepdims=True), 1e-6)
        m.polygons.foreach_set('use_smooth', np.ones(n // 3, bool))
        m.normals_split_custom_set([tuple(v) for v in nor.tolist()])
        self.meshes[key] = m
        return m

    def put(self, name, x, y, turn=0.0, size=1.0, z=None, tint=None, flip=False, lean=0.0):
        """放一個模型。z 不給就站在地上；大地圖的模型自動放大成公尺。"""
        o = bpy.data.objects.new(name, self.mesh(name, tint))
        k = size * (KM if name.startswith('realm') else 1)
        o.scale = (k, -k if flip else k, k)
        o.location = (x, y, self.height(x, y) if z is None else z)
        o.rotation_euler = (lean, 0, math.radians(turn))
        self.scene.collection.objects.link(o)
        return o

    def tree(self, kind, x, y, high=7.0, z=None):
        return self.put(f'realm-tree-{kind}', x, y, self.rnd.uniform(0, 360), high / 3.5 / KM, z=z)

    # ---- 自己拼的小東西：只有箱子、柱子、布 ----

    def solid(self, verts, faces, mat, name='solid', smooth=False):
        m = bpy.data.meshes.new(name)
        m.from_pydata(verts, [], faces)
        m.materials.append(mat)
        m.update()
        if smooth:
            m.polygons.foreach_set('use_smooth', np.ones(len(faces), bool))
        o = bpy.data.objects.new(name, m)
        self.scene.collection.objects.link(o)
        return o

    def box(self, x, y, z, w, l, h, mat, turn=0.0, bevel=.02):
        """中心在 (x, y)、底在 z 的箱子。"""
        v = [(a * w / 2, b * l / 2, c * h) for c in (0, 1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        f = [(3, 2, 1, 0), (4, 5, 6, 7)] + [(i, (i + 1) % 4, (i + 1) % 4 + 4, i + 4) for i in range(4)]
        o = self.solid(v, f, mat, 'box')
        o.location = (x, y, z); o.rotation_euler = (0, 0, math.radians(turn))
        if bevel:
            b = o.modifiers.new('b', 'BEVEL'); b.width, b.segments = bevel, 2
        return o

    def rod(self, a, b, r, mat, sides=8, r1=None):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        u = d.orthogonal().normalized(); w = d.cross(u)
        r1 = r if r1 is None else r1
        ring = lambda c, q: [tuple(c + (u * math.cos(t) + w * math.sin(t)) * q) for t in (i * math.tau / sides for i in range(sides))]
        f = [(i, (i + 1) % sides, (i + 1) % sides + sides, i + sides) for i in range(sides)] + [tuple(range(sides))[::-1], tuple(range(sides, 2 * sides))]
        return self.solid(ring(a, r) + ring(b, r1), f, mat, 'rod')

    def lathe(self, x, y, z, path, mat, sides=20):
        """繞 z 轉一圈的形體：缸、甕、囤。path 是 (半徑, 高) 的點列。"""
        v, f = [], []
        for r, h in path:
            v += [(r * math.cos(i * math.tau / sides), r * math.sin(i * math.tau / sides), h) for i in range(sides)]
        for j in range(len(path) - 1):
            f += [(j * sides + i, j * sides + (i + 1) % sides, (j + 1) * sides + (i + 1) % sides, (j + 1) * sides + i) for i in range(sides)]
        o = self.solid(v, f, mat, 'lathe', True)
        o.location = (x, y, z)
        return o

    def cloth(self, pts, mat, sag=.1, n=10):
        """四個角撐開的一塊布，中間垂下 sag。"""
        a, b, c, d = (Vector(p) for p in pts)
        v, f = [], []
        for i in range(n + 1):
            for j in range(n + 1):
                s, t = i / n, j / n
                q = a.lerp(b, s).lerp(d.lerp(c, s), t)
                q.z -= sag * 4 * (s * (1 - s) + t * (1 - t)) / 2
                v.append(tuple(q))
        for i in range(n):
            for j in range(n):
                k = i * (n + 1) + j
                f.append((k, k + 1, k + n + 2, k + n + 1))
        o = self.solid(v, f, mat, 'cloth', True)
        o.modifiers.new('s', 'SOLIDIFY').thickness = .03
        return o

    # ---- 地面 ----

    height = staticmethod(lambda x, y: 0.0)

    def ground(self, paint, size=90.0, step=.5, rough=.06, rise=None):
        """地面。paint(x, y) 給每一點的顏色（sRGB，0 到 1，可以整批算），rise(x, y) 給高低。"""
        n = int(size * 2 / step) + 1
        g = np.linspace(-size, size, n, dtype=np.float32)
        x, y = np.meshgrid(g, g)
        up = np.zeros_like(x) if rise is None else rise(x, y)
        if rise is not None:
            self.height = lambda a, b: float(rise(np.array([a], np.float32), np.array([b], np.float32))[0])
        v = np.stack((x, y, up), -1).reshape(-1, 3)
        i = (np.arange(n - 1)[:, None] * n + np.arange(n - 1)).ravel()
        f = np.stack((i, i + 1, i + n + 1, i + n), 1)
        m = bpy.data.meshes.new('ground')
        m.vertices.add(len(v)); m.vertices.foreach_set('co', v.ravel().astype(np.float32))
        m.loops.add(f.size); m.loops.foreach_set('vertex_index', f.ravel().astype(np.int32))
        m.polygons.add(len(f)); m.polygons.foreach_set('loop_start', np.arange(0, f.size, 4, dtype=np.int32))
        c = np.ones((len(v), 4), np.float32); c[:, :3] = linear(np.clip(paint(x, y), 0, 1)).reshape(-1, 3)
        m.attributes.new('Col', 'FLOAT_COLOR', 'POINT').data.foreach_set('color', c.ravel())
        m.polygons.foreach_set('use_smooth', np.ones(len(f), bool))
        m.update()
        mat = self.material('paint').copy(); mat.name = 'soil'
        for q in mat.node_tree.nodes:
            if q.type == 'BUMP':
                q.inputs['Strength'].default_value, q.inputs['Distance'].default_value = .8, rough
        m.materials.append(mat)
        o = bpy.data.objects.new('ground', m)
        self.scene.collection.objects.link(o)
        return o

    def tufts(self, where, many, mat, high=.35, wide=.3, blades=7):
        """一叢一叢的草或莊稼。where(rnd) 給位置，給 None 就跳過。"""
        v, f = [], []
        r = self.rnd
        for _ in range(many):
            at = where(r)
            if at is None:
                continue
            x, y = at[:2]; h0 = high * (at[2] if len(at) > 2 else 1); z = self.height(x, y)
            for _ in range(blades):
                a, h, w = r.uniform(0, math.tau), h0 * r.uniform(.6, 1.15), .035 * h0 / .35 + .01
                dx, dy = math.cos(a), math.sin(a); out = wide * r.uniform(.2, 1)
                bx, by = x + dx * wide * .25 * r.random(), y + dy * wide * .25 * r.random()
                k = len(v)
                v += [(bx - dy * w, by + dx * w, z), (bx + dy * w, by - dx * w, z), (bx + dx * out * .45 + dy * w * .8, by + dy * out * .45 - dx * w * .8, z + h * .65), (bx + dx * out * .45 - dy * w * .8, by + dy * out * .45 + dx * w * .8, z + h * .65), (bx + dx * out, by + dy * out, z + h)]
                f += [(k, k + 1, k + 2, k + 3), (k + 3, k + 2, k + 4)]
        return self.solid(v, f, mat, 'tufts') if v else None

    # ---- 光、鏡頭、算圖 ----

    def light(self, az=215.0, up=38.0, sun=5.2, warm=(1, .86, .66), sky=(.60, .72, .92), fill=.62, soft=2.0):
        """日光從方位 az（度，從 +x 逆時針）、仰角 up 照過來。"""
        l = bpy.data.lights.new('sun', 'SUN')
        l.energy, l.color, l.angle = sun, warm, math.radians(soft)
        o = bpy.data.objects.new('sun', l)
        a, e = math.radians(az), math.radians(up)
        o.rotation_euler = Vector((math.cos(a) * math.cos(e), math.sin(a) * math.cos(e), math.sin(e))).to_track_quat('Z', 'Y').to_euler()
        self.scene.collection.objects.link(o)
        w = self.scene.world = bpy.data.worlds.new('w')
        w.use_nodes = True
        w.node_tree.nodes['Background'].inputs[0].default_value = (*sky, 1)
        w.node_tree.nodes['Background'].inputs[1].default_value = fill

    def camera(self, at, look, lens=50.0):
        c = bpy.data.cameras.new('cam')
        c.lens, c.clip_end = lens, 2000
        o = bpy.data.objects.new('cam', c)
        o.location = at
        o.rotation_euler = (Vector(at) - Vector(look)).to_track_quat('Z', 'Y').to_euler()
        self.scene.collection.objects.link(o)
        self.scene.camera = o

    def shoot(self, path, size=(768, 576), samples=48):
        """算圖。存成 path.exr：顏色、遠近、法線、哪個東西，後面上色和勾線用。"""
        s = self.scene
        s.render.engine = 'CYCLES'
        s.cycles.device, s.cycles.samples, s.cycles.use_denoising = 'CPU', samples, True
        s.cycles.max_bounces, s.cycles.transparent_max_bounces = 5, 12
        s.render.threads_mode, s.render.threads = 'FIXED', int(os.environ.get('CORES', 4))
        s.render.resolution_x, s.render.resolution_y = size
        s.render.film_transparent = True
        s.view_settings.view_transform = 'Standard'
        v = s.view_layers[0]
        v.use_pass_z = v.use_pass_normal = v.use_pass_object_index = True
        for i, o in enumerate(s.objects):
            o.pass_index = i % 997 + 1
        s.render.image_settings.media_type = 'MULTI_LAYER_IMAGE'
        s.render.image_settings.file_format = 'OPEN_EXR_MULTILAYER'
        s.render.image_settings.color_depth = '16'
        s.render.filepath = path
        bpy.ops.render.render(write_still=True)

    def plumes(self):
        """冒煙的地方在畫面上的哪裡：(橫、直，都是 0 到 1、從左上角量，多大)。"""
        from bpy_extras.object_utils import world_to_camera_view
        bpy.context.view_layer.update()
        o = []
        for x, y, z, k in self.smoke:
            p = world_to_camera_view(self.scene, self.scene.camera, Vector((x, y, z)))
            o.append((p.x, 1 - p.y, k * 4.5 / p.z))
        return o
