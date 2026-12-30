"""第一步：把 Blender 原始檔的底色烘到頂點（顏色屬性 Bake），另存一份，之後各兵種都從這份轉。

用法：python bake.py <原始檔.blend> <輸出.blend>
需要 Python 3.13 和 bpy：pip install bpy==5.3.1 numpy
"""
import sys

import bpy

SRC, OUT = sys.argv[-2], sys.argv[-1]
bpy.ops.wm.open_mainfile(filepath=SRC)
sc = bpy.context.scene
sc.render.engine, sc.cycles.device, sc.cycles.samples = 'CYCLES', 'CPU', 4
# 金屬的漫射色是黑的，不能直接烘 DIFFUSE，所以把底色改接到發光
for m in bpy.data.materials:
    nt = m.node_tree
    bsdf = nt and next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    out = nt and next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.is_active_output), None)
    if not bsdf or not out:
        continue
    em, src = nt.nodes.new('ShaderNodeEmission'), bsdf.inputs['Base Color']
    if src.is_linked:
        nt.links.new(src.links[0].from_socket, em.inputs[0])
    else:
        em.inputs[0].default_value = src.default_value
    nt.links.new(em.outputs[0], out.inputs[0])
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    a = o.data.color_attributes.new('Bake', 'FLOAT_COLOR', 'POINT')
    o.data.color_attributes.active_color = a
    o.data.color_attributes.render_color_index = list(o.data.color_attributes).index(a)
    o.hide_render = o.hide_viewport = False
    o.hide_set(False)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type='EMIT', target='VERTEX_COLORS')
    print('烘好', o.name, flush=True)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
