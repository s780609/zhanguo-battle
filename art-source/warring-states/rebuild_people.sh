#!/bin/bash
# 臉換過以後把所有人物重新匯出、重做低面數版本。貼圖沿用 tex_cache; 不相干的工作平行跑
cd "$(dirname "$0")"; export BAKE_ONLY=${BAKE_ONLY:-none}      # none = 全部沿用 tex_cache, 只重新匯出
if [ -z "$LOD_ONLY" ]; then                                      # LOD_ONLY=1: 模型沒變, 只重做低面數版本
.venv/bin/python build_ji_bing.py > exp_ji.log 2>&1 &
UNIT=che .venv/bin/python build_ji_bing.py > exp_che.log 2>&1 &
.venv/bin/python build_bu_zu.py > exp_bz3.log 2>&1 &
wait
bad=$(grep -L "^DONE" exp_ji.log exp_che.log exp_bz3.log); [ -z "$bad" ] || { echo "匯出沒跑完: $bad" | tee pack.log; exit 1; }
fi
L() { .venv/bin/python make_lod.py "$@" 2>&1 | grep "tris\|Error\|Traceback" ; }
(L wei_wuzu.gltf nu_bing.gltf chang_ji.gltf qi_jiji.gltf han_jinnu.gltf heads/head_a.gltf heads/head_e.gltf > lodp1.log 2>&1) &
(L ji_bing.gltf gong_bing.gltf dun_bing.gltf chu_xijia.gltf yan_beiqi.gltf heads/head_b.gltf heads/head_f.gltf > lodp2.log 2>&1) &
(L che_bing.gltf qin_ruishi.gltf zhao_qishe.gltf qi_jiji_lan.gltf zhu_jiang.gltf heads/head_c.gltf heads/head_g.gltf > lodp3.log 2>&1) &
(L zhong_qibing.gltf jiang_qibing.gltf qin_ruishi_hei.gltf heads/head_d.gltf heads/head_h.gltf > lodp4.log 2>&1) &
wait
.venv/bin/python pack_shared.py > pack.log 2>&1
echo "REBUILD_DONE $?" >> pack.log
