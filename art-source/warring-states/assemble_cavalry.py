"""把騎兵放到馬上 (檢查坐姿與對位, 也是引擎裡組裝方式的示範)。
用法: [HACT=Idle|Walk|Gallop] [RACT=Ride|Ride_Thrust] [FRAME=1] python assemble_cavalry.py   ->  cavalry_team.blend      (重騎兵 + 披甲戰馬)
      TEAM=zhao [RACT=Ride|Ride_Aim_Bow] ... python assemble_cavalry.py                        ->  zhao_team.blend         (趙國胡服騎射 + 戰馬)
對位規則: 騎兵骨架的原點放到馬骨架的 saddle 骨頭上並跟著它轉; 馬的 rein 骨 (韁繩末端) 移到騎兵執韁那隻手的握點
          (重騎兵 prop.L; 胡服騎射左手拿弓, 用 prop.R; 開弓的動作 Ride_Aim_Bow 放開韁繩, rein 留在鞍前不動)。"""
import bpy, os
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
HACT, RACT, FRAME = os.environ.get('HACT', 'Idle'), os.environ.get('RACT', 'Ride'), int(os.environ.get('FRAME', '1'))
TEAM = os.environ.get('TEAM', '')
ZHAO = TEAM == 'zhao'
bpy.ops.wm.read_factory_settings(use_empty=True)


def load(path, action, hide=(), face=None):
    if face == 'auto':                           # 沒指定 FACE 就用該兵種在 faces.json 的第一張
        import json
        face = json.load(open(os.path.join(HERE, 'faces.json')))[os.path.basename(path).replace('_full_', '').split('.')[0]][0]
    before = set(bpy.data.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=os.path.join(HERE, path))
    obs = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in obs if o.type == 'ARMATURE')
    act = next(a for a in bpy.data.actions if a not in acts and a.name.split('.')[0] == action)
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


if TEAM == 'yan':                                # 燕國北騎 + 燕馬 (有馬鐙: 把 stirrup.L/R 兩根骨頭轉向騎者的腳)
    horse = load('renders/_full_horse_yan.glb', HACT)
    rider = load('renders/_full_yan_beiqi.glb', RACT, face=os.environ.get('FACE', 'auto'))
    REIN_HAND = None if RACT == 'Ride_Aim_Bow' else 'prop.R'
elif TEAM in ('jiang', 'weiqi'):                 # 主將 / 主將騎兵 + 騎乘戰馬
    horse = load('renders/_full_horse_riding.glb', HACT)
    rider = load('renders/_full_%s.glb' % ('zhu_jiang' if TEAM == 'jiang' else 'jiang_qibing'), RACT, face=os.environ.get('FACE', 'auto'))
    REIN_HAND = 'prop.L'
elif ZHAO:
    horse = load('renders/_full_horse_riding.glb', HACT)
    rider = load('renders/_full_zhao_qishe.glb', RACT, face=os.environ.get('FACE', 'auto'))
    REIN_HAND = None if RACT == 'Ride_Aim_Bow' else 'prop.R'
else:
    horse = load('renders/_full_horse_armored.glb', HACT, hide=('Mane',))
    rider = load('renders/_full_zhong_qibing.glb', RACT, face=os.environ.get('FACE', 'auto'))
    REIN_HAND = 'prop.L'
bpy.context.scene.frame_set(FRAME)
bpy.context.view_layer.update()
sb = horse.pose.bones['saddle']
rider.matrix_world = horse.matrix_world @ sb.matrix @ sb.bone.matrix_local.inverted() @ Matrix.Translation(sb.bone.head_local)
bpy.context.view_layer.update()
if REIN_HAND:
    hand = rider.matrix_world @ rider.pose.bones[REIN_HAND].head
    rb = horse.pose.bones['rein']
    M = rb.matrix.copy()
    M.translation = horse.matrix_world.inverted() @ hand
    rb.matrix = M
    bpy.context.view_layer.update()
for sfx in ('.L', '.R'):                         # 馬鐙: 繞掛點轉並沿掛點到踏板的方向伸縮, 讓踏板對到騎者的腳底
    pb = horse.pose.bones.get('stirrup' + sfx)
    if pb is None:
        continue
    ob = bpy.data.objects['Stirrup' + sfx]
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    zmin = min(v.z for v in vs)
    low = [v for v in vs if v.z < zmin + 0.012]
    tread = horse.matrix_world.inverted() @ (sum(low, Vector()) / len(low))             # 踏板的位置 (glTF 的骨頭沒有長度, 由網格最低的一圈點取得)
    fb = rider.pose.bones['foot' + sfx]
    sole = horse.matrix_world.inverted() @ rider.matrix_world @ (fb.head.lerp(fb.tail, 0.30))
    sole.z -= 0.085
    h = pb.head.copy()
    q = (tread - h).normalized().rotation_difference((sole - h).normalized())
    k = (sole - h).length / (tread - h).length
    ax = (sole - h).normalized()
    S = Matrix.Scale(k, 4, ax)                                                       # 只沿鐙革的方向伸縮
    pb.matrix = Matrix.Translation(h) @ S @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ pb.matrix
    bpy.context.view_layer.update()
    for path in ('location', 'rotation_quaternion', 'scale'):                        # 動作裡每根骨頭都有關鍵格: 把這一格寫回去, 換影格重算時才不會被蓋掉
        pb.keyframe_insert(path, frame=FRAME)
OUT = {'yan': 'yan_team.blend', 'jiang': 'jiang_team.blend', 'weiqi': 'weiqi_team.blend', 'zhao': 'zhao_team.blend'}.get(TEAM, 'cavalry_team.blend')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, OUT))
print('saved', OUT)
