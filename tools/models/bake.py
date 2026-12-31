"""第一步：把 Blender 原始檔的底色烘到頂點（顏色屬性 Bake），另存一份，之後各兵種都從這份轉。

用法：python bake.py <原始檔.blend> <輸出.blend> [零件名稱的開頭 ...]
需要 Python 3.13 和 bpy：pip install bpy==5.3.1 numpy

底色裡有環境遮蔽（四公分內有東西就變暗）。原始檔把所有兵種的零件和八顆頭都放在同一個位置，全部打開會互相遮暗，
多做一個兵種，舊兵種就跟著變色。所以每個零件只和同一個兵種身上的東西一起烘，頭只算自己。

後面寫了零件名稱的開頭，就只烘那些零件，輸出檔也只留它們：後來才加的兵器、換過的臉存成 <原始檔>_add.blend，
和原本烘好的檔放在一起，build_units.py 會先用這一份，其他零件的顏色一點都不會變。
"""
import json
import os
import sys

import bpy

SRC, OUT, *ONLY = sys.argv[1:]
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
parts = [o for o in bpy.data.objects if o.type == 'MESH']
table = os.path.splitext(SRC)[0] + '_units.json'      # 每個兵種用哪些零件；沒有這個檔就是整個檔案只有一個兵種
units = [set(x) for x in json.load(open(table, encoding='utf-8')).values()] if os.path.exists(table) else [{o.name for o in parts if not o.hide_render}]



def worn(o):
    """和 o 一起穿在身上的零件：第一個用到它的兵種。頭和沒人用的零件（箭、備用的兵器）只算自己。"""
    if o.name.startswith('Head_'):
        return {o.name}
    return {n for n in next((u for u in units if o.name in u), ()) if not n.startswith('Head_')} | {o.name}


todo = [o for o in parts if not ONLY or o.name.startswith(tuple(ONLY))]
for o in todo:
    near = worn(o)
    for x in parts:
        x.hide_render = x.hide_viewport = x.name not in near
    a = o.data.color_attributes.new('Bake', 'FLOAT_COLOR', 'POINT')
    o.data.color_attributes.active_color = a
    o.data.color_attributes.render_color_index = list(o.data.color_attributes).index(a)
    o.hide_set(False)
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.bake(type='EMIT', target='VERTEX_COLORS')
    print('烘好', o.name, flush=True)
for o in parts:      # 全部打開再存：隱藏的零件下次開檔不會跟著骨頭擺，會停在原點
    if o in todo:
        o.hide_render = o.hide_viewport = False
    else:
        bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
