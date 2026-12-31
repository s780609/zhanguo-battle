"""把戰車、兩匹服馬、三名乘員組在一起 (檢查對位與比例, 也是引擎裡組裝方式的示範)。
用法: python assemble_chariot.py   ->  chariot_team.blend
對位規則: 乘員骨架的原點放到戰車骨架 seat.L / seat.C / seat.R 骨頭上; 馬骨架的原點放到 hitch.L / hitch.R。"""
import bpy, os
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path, action, hide=(), face=None):
    before = set(bpy.data.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, path))
    obs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in obs if o.type == 'ARMATURE')
    new_acts = [a for a in bpy.data.actions if a not in acts]
    act = next(a for a in new_acts if a.name.split('.')[0] == action or a.name == action)
    arm.animation_data_create()
    arm.animation_data.action = act
    try:
        if arm.animation_data.action_slot is None and act.slots:
            arm.animation_data.action_slot = act.slots[0]
    except Exception as e:
        print('slot', e)
    for o in obs:
        base = o.name.split('.')[0]
        if base in hide or (face and base.startswith('Head_') and base != 'Head_' + face):
            o.hide_render = o.hide_viewport = True
    arm.hide_render = True
    return arm


car = load('renders/_full_chariot.glb', 'Rest', hide=('Box_Near', 'Box_Mid', 'Box_Far', 'Wheel_Near', 'Wheel_Far', 'Axle_Low', 'Pole_Low'))      # 低面數的替代品不要
bpy.context.view_layer.update()


def bone_pos(name):
    return car.matrix_world @ car.pose.bones[name].head


for side in ('L', 'R'):
    h = load('renders/_full_horse.glb', 'Idle', hide=())
    h.location = bone_pos('hitch.' + side)
CREW = {
    'L': dict(action='Hold_Bow', face='B', hide=('Helmet', 'Ji_Halberd')),                                  # 車左: 弓手 (束髮, 背箭箙)
    'C': dict(action='Drive', face='E', hide=('Hair', 'Quiver', 'Quiver_Strap', 'Bow', 'Ji_Halberd')),      # 御者
    'R': dict(action='Stand_Ready', face='F', hide=('Hair', 'Quiver', 'Quiver_Strap', 'Bow')),              # 車右: 戟兵
}
for side, c in CREW.items():
    a = load('renders/_full_che_bing.glb', c['action'], c['hide'], c['face'])
    a.location = bone_pos('seat.' + side)
bpy.context.scene.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, 'chariot_team.blend'))
print('saved chariot_team.blend')
