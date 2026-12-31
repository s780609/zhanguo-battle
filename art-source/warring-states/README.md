# 戰國兵種 3D 模型（Blender 腳本）

照設定圖用 Blender 腳本建出來的寫實比例模型，含骨架、蒙皮、動作和烘好的貼圖，另有三級低面數版本（`lod/`）。每個兵種的身體、臉、武器是分開的組件，組成部隊時可以各自替換；所有人物（步兵、車兵、騎兵）共用同一副 36 根骨頭的骨架，所以臉、劍、動作可以互換。只是原始檔備份，不會包進遊戲。

| 兵種 | 主檔 | 建模腳本 | 設定圖 |
|---|---|---|---|
| 魏武卒（重裝步兵） | `wei_wuzu.gltf` | `build_wei_wuzu.py` | — |
| 戟兵（皮甲） | `ji_bing.gltf` | `build_ji_bing.py` | `refs/ji_bing.jpg` |
| 戰馬（駕車的服馬） | `horse.gltf` | `build_horse.py` | `refs/horse.jpg` |
| 戰車（單輈雙輪） | `chariot.gltf` | `build_chariot.py` | `refs/chariot.jpg` |
| 車兵（戰車上的三名乘員） | `che_bing.gltf` | `UNIT=che build_ji_bing.py` | `refs/chariot.jpg` |
| 弩兵 | `nu_bing.gltf` | `build_bu_zu.py` | `refs/nu_bing.png` |
| 弓兵 | `gong_bing.gltf` | `build_bu_zu.py` | `refs/gong_bing.png` |
| 長戟步兵 | `chang_ji.gltf` | `build_bu_zu.py` | `refs/chang_ji.png` |
| 盾兵 | `dun_bing.gltf` | `build_bu_zu.py` | `refs/dun_bing.png` |
| 秦國銳士 | `qin_ruishi.gltf` | `build_bu_zu.py` | `refs/qin_ruishi.png` |
| 重騎兵 | `zhong_qibing.gltf` | `build_bu_zu.py` | `refs/zhong_qibing.jpg` |
| 披甲戰馬（重騎兵的坐騎） | `horse_armored.gltf` | `UNIT=armored build_horse.py` | `refs/armored_horse.png` |
| 趙國胡服騎射（騎射手） | `zhao_qishe.gltf` | `build_bu_zu.py`（零件寫在 `zhao_parts.py`） | `refs/zhao_qishe.jpg` |
| 趙國戰馬（騎射手的坐騎） | `horse_riding.gltf` | `UNIT=riding build_horse.py` | `refs/zhao_horse.jpg` |
| 齊國技擊 | `qi_jiji.gltf` | `build_bu_zu.py`（零件寫在 `qi_parts.py`） | `refs/qi_jiji.jpg` |
| 齊國技擊（藍袍版） | `qi_jiji_lan.gltf` | `build_bu_zu.py`（零件寫在 `qi_lan_parts.py`） | `refs/qi_jiji_v2.jpg` |
| 楚國犀甲兵 | `chu_xijia.gltf` | `build_bu_zu.py`（零件寫在 `chu_parts.py`） | `refs/chu_xijia.jpg` |
| 韓國勁弩 | `han_jinnu.gltf` | `build_bu_zu.py`（零件寫在 `han_parts.py`） | `refs/han_jinnu.jpg` |
| 燕國北騎（騎射手） | `yan_beiqi.gltf` | `build_bu_zu.py`（零件寫在 `yan_parts.py`） | `refs/yan_beiqi.jpg` |
| 燕國戰馬（北騎的坐騎） | `horse_yan.gltf` | `UNIT=yan build_horse.py`（加件寫在 `horse_yan.py`） | `refs/yan_horse.jpg` |
| 主將 | `zhu_jiang.gltf` | `build_bu_zu.py`（零件寫在 `jiang_parts.py`） | `refs/zhu_jiang.jpg` |
| 主將騎兵 | `jiang_qibing.gltf` | `build_bu_zu.py`（零件寫在 `jiang_parts.py`） | `refs/zhu_jiang_qibing.jpg` |
| 秦國銳士（高辨識度版） | `qin_ruishi_hei.gltf` | `build_bu_zu.py`（零件寫在 `jiang_parts.py`） | `refs/qin_ruishi_v2.jpg` |

**臉**（八種，所有人物共用；上排正面、下排側轉，左起 `Head_A` 到 `Head_H`）

![八種臉](previews/faces.jpg)

每個兵種配的三張臉（由上到下是 `faces.json` 裡的順序，角落的字母是哪一張臉）

![各兵種的臉](previews/unit_faces.jpg)

**魏武卒**

![魏武卒三視圖](previews/wei_wuzu_three_view.jpg)
![動作](previews/wei_wuzu_actions.jpg)
![特寫](previews/wei_wuzu_closeup.jpg)

**戟兵**（三視圖、揮戟、蹲下；右邊兩張換了 `Head_A`、`Head_D`）

![戟兵](previews/ji_bing.jpg)
![戟兵近照](previews/ji_bing_closeup.jpg)

**戰馬**（三視圖、斜側、`Walk`、`Gallop`）

![戰馬](previews/horse.jpg)

**戰車**（車體、兩匹服馬、三名乘員組在一起：車右戟兵、御者、車左弓手）

![戰車](previews/chariot_team.jpg)

**灰綠袍系列**（各為正面、側面、背面，加一個動作；同一副身體換零件）

弩兵（`Aim_Crossbow`）

![弩兵](previews/nu_bing.jpg)

弓兵（`Aim_Bow`）

![弓兵](previews/gong_bing.jpg)

長戟步兵（`Strike_Ji`）

![長戟步兵](previews/chang_ji.jpg)

盾兵（`Strike_Ge`）

![盾兵](previews/dun_bing.jpg)

秦國銳士（`Slash`）

![秦國銳士](previews/qin_ruishi.jpg)

重騎兵（下馬的站姿、`Strike_Spear`）

![重騎兵](previews/zhong_qibing.jpg)

**披甲戰馬**

![披甲戰馬](previews/horse_armored.jpg)

披甲戰馬奔跑（`Gallop` 第 3、9、13 格）：當胸、搭後的下半截跟著前後腿擺動

![披甲戰馬奔跑](previews/horse_armored_gallop.jpg)

**重騎兵上馬**（左兩張 `Ride` 配馬的 `Idle`；右兩張 `Ride_Thrust` 配 `Gallop`）

![重騎兵與披甲戰馬](previews/cavalry.jpg)

**趙國胡服騎射**（三視圖、`Aim_Bow`）

![趙國胡服騎射](previews/zhao_qishe.jpg)

趙國戰馬

![趙國戰馬](previews/horse_riding.jpg)

騎射手上馬（左兩張 `Ride` 配馬的 `Idle`；右三張 `Ride_Aim_Bow` 配 `Gallop`，放開韁繩轉向左前方開弓）

![胡服騎射與戰馬](previews/zhao_cavalry.jpg)

**齊國技擊**（三視圖、`Strike_Ji`）

![齊國技擊](previews/qi_jiji.jpg)

**楚國犀甲兵**（三視圖、`Strike_Ji`；下面是近照）

![楚國犀甲兵](previews/chu_xijia.jpg)
![楚國犀甲兵近照](previews/chu_xijia_closeup.jpg)

**齊國技擊（藍袍版）**（三視圖、`Strike_Ji`；下面是近照）

![齊國技擊藍袍版](previews/qi_jiji_lan.jpg)
![齊國技擊藍袍版近照](previews/qi_jiji_lan_closeup.jpg)

**韓國勁弩**（三視圖、`Aim_Crossbow`；下面是近照）

![韓國勁弩](previews/han_jinnu.jpg)
![韓國勁弩近照](previews/han_jinnu_closeup.jpg)

**燕國北騎**（三視圖、`Aim_Bow`；下面是近照）

![燕國北騎](previews/yan_beiqi.jpg)
![燕國北騎近照](previews/yan_beiqi_closeup.jpg)

燕國戰馬

![燕國戰馬](previews/horse_yan.jpg)

北騎上馬（左兩張 `Ride` 配馬的 `Idle`；右邊 `Ride_Aim_Bow` 配 `Gallop`；馬鐙已轉到腳下）

![燕國北騎與戰馬](previews/yan_cavalry.jpg)

**主將**（三視圖、`Strike_Spear`；下面是近照）

![主將](previews/zhu_jiang.jpg)
![主將近照](previews/zhu_jiang_closeup.jpg)

**主將騎兵**（三視圖、`Strike_Spear`；下面左邊是近照，右邊是主將和主將騎兵上馬，馬是 `horse_riding.gltf`）

![主將騎兵](previews/jiang_qibing.jpg)
![主將與主將騎兵上馬](previews/jiang_cavalry.jpg)

**秦國銳士（高辨識度版）**（三視圖、`Strike_Ji`；下面是近照）

![秦國銳士高辨識度版](previews/qin_ruishi_hei.jpg)
![秦國銳士高辨識度版近照](previews/qin_ruishi_hei_closeup.jpg)

**秦銳士的雙手長劍與鞘**（遊戲裡的銳士用這一組；劍全長 1.24 公尺，各是側面和正面）

![秦銳士的雙手長劍與鞘](previews/ruishi_sword.jpg)

**走、跑、受擊、倒地**（所有人物共用；上排 `Walk`、`Run`、`Hit`、`Death` 第 14 格，下排 `Death` 第 20、26、40 格：跪下、往前趴倒、兵器脫手落地）

![走跑受擊倒地](previews/actions_move.jpg)

**獨立的箭與弩矢**（上：箭 0.80 公尺；下：弩矢 0.42 公尺）

![箭與弩矢](previews/projectiles.jpg)

**低面數版本**（長戟步兵，原檔與 LOD1–3）

![LOD](previews/lod.jpg)

戰車（原檔與 LOD1–3）

![戰車 LOD](previews/chariot_lod.jpg)

## 檔案

模型是 `.gltf`（場景、骨架、動作的描述）＋ `.bin`（網格與動作資料）＋ `textures/` 裡的 JPEG 三種檔案一組，搬動時要一起搬、相對位置不變。貼圖全部集中在 `textures/`，同一張圖只存一份：灰綠袍系列十五個兵種共用同一套、八張臉和劍全部人物共用、三種馬共用馬身那張。同系列的主檔也共用 `.bin`（`bu_zu.bin` 給灰綠袍系列十五個兵種，`ji_che.bin` 給戟兵和車兵），重複的網格只存一份。

| 檔案 | 內容 |
|---|---|
| `textures/` | 所有模型共用的貼圖，檔名是 `<材質名>_color.jpg`、`_orm.jpg`、`_normal.jpg`（見下面「貼圖」） |
| `lod/` | 低面數版本：`<名稱>_lod1.gltf`、`_lod2`、`_lod3`，骨架、動作、材質、貼圖都和原檔相同，可以直接替換（見下面「低面數版本」） |
| `wei_wuzu.gltf`（＋`wei_wuzu.bin`） | 魏武卒主檔：身體、盔甲、兜鍪、隨身裝備，加上預設的臉（`faces.json` 裡該兵種的第一張）；含骨架、蒙皮、全部動作和貼圖。**不含武器** |
| `ji_bing.gltf`（＋`ji_che.bin`） | 戟兵主檔：皮甲、皮冑、長袖袍、綁腿、劍鞘、乾糧袋，加上 `Head_A`；骨架和動作同上。**不含武器** |
| `heads/head_a.gltf` … `head_h.gltf` | 八種臉，各自一個蒙皮網格（皮膚＋鬚眉＋眼）和自己的貼圖；所有人物共用 |
| `weapons/ge_halberd.gltf` | 戈，原點在握點，座標是 `prop.L` 骨頭的區域座標 |
| `weapons/ji_halberd.gltf` | 戟（矛頭＋橫枝），座標是 `prop.R` 骨頭的區域座標 |
| `weapons/crossbow.gltf` | 弩，原點在握點，座標是 `prop.R` 骨頭的區域座標 |
| `weapons/sword_sheathed.gltf` | 插在鞘裡的劍，座標是 `scabbard` 骨頭的區域座標；所有步兵共用 |
| `weapons/sword.gltf` | 拔出來的劍，握把中心在原點，劍身朝 +Y，可以直接掛到 `prop.L` / `prop.R` |
| `weapons/bow.gltf` | 弓（上了弦），座標是 `prop.L` 骨頭的區域座標；弓兵、車左和胡服騎射共用 |
| `weapons/crossbow_light.gltf` | 弩兵的弩，座標是 `prop.R` |
| `weapons/long_ji.gltf`、`ge_long.gltf`、`spear.gltf`、`long_sword.gltf` | 長戟、長柄戈、騎兵的矛、秦銳士的長銅劍，座標都是 `prop.R`；長柄的鐏在站姿時剛好拄地 |
| `weapons/shield.gltf` | 盾兵的大盾（紅漆面、銅包邊與盾泡，背面是木板、橫帶和握把），座標是 `prop.L` |
| `weapons/ji_cross.gltf` | 齊國技擊的十字戟（矛頭＋橫出的援與內，全長約 2.3 公尺），座標是 `prop.R` |
| `weapons/ji_yue.gltf` | 楚國犀甲兵的鉞戟（矛頭＋月牙形鉞刃＋背後的小枝，朱漆柄、紅纓，全長約 2.45 公尺；2,696 個三角面），座標是 `prop.R` |
| `weapons/ji_duan.gltf` | 齊國技擊藍袍版的短戟（矛頭＋月牙形的橫刃＋背後的小枝，全長約 1.75 公尺；2,468 個三角面），座標是 `prop.R` |
| `weapons/jin_nu.gltf` | 韓國勁弩的強弩（輕弩放大 1.28 倍，弩臂加銅飾與纏繩、弩機兩側有銅護片、前端有腳蹬；2,972 個三角面），座標是 `prop.R` |
| `weapons/mao_ying.gltf` | 主將和主將騎兵的纓矛（金色矛葉、兩道凸箍的骹、骹下一束紅纓，全長約 2.4 公尺；2,036 個三角面），座標是 `prop.R` |
| `weapons/pi_chang.gltf` | 秦國銳士高辨識度版的長鈹（長柄上裝一把劍身，有銅格，柄上纏繩，全長約 2.4 公尺；3,008 個三角面），座標是 `prop.R` |
| `weapons/ruishi_sword.gltf` | 遊戲裡秦銳士用的雙手長劍：冷白的刃、中灰的劍面、深色的脊，銅護手寬 14 公分，朱繩和黑革纏的柄；全長 1.24 公尺、198 個三角面。座標是 `prop.R`，握點到劍尖 1.0 公尺 |
| `weapons/arrow.gltf`、`weapons/bolt.gltf` | 射出去用的箭（全長 0.80 公尺）和弩矢（0.42 公尺）。原點在桿的正中央，檔案的 +Y 是飛行方向（鏃尖在 y = +0.40 / +0.21，尾端在 y = −0.40 / −0.21）；452 / 400 個三角面，兩者共用一張 512 的貼圖 |
| `wei_wuzu.blend`、`ji_bing.blend` | Blender 5.3 檔，含程序化材質（Cycles）和 UV；八張臉和武器都在裡面，只顯示預設的那張 |
| `horse.gltf`、`horse.blend` | 戰馬：棗騮馬身、鬃尾、轡頭、鞍布與挽具；25 根骨頭，動作 `Idle`、`Walk`（32 格循環）、`Gallop`（16 格循環）。`Reins` 是由銜拉到車衡的轡繩，單獨使用時可以關掉。背上的鞍布是獨立物件 `HarnessPad`（蒙皮，離馬身 1.6–2.2 公分），皮帶和銅飾在 `Harness`；布底下的馬身已經挖掉，所以 `HarnessPad` 要一直放著，關掉會看到洞 |
| `horse_sdf.py`、`build_horse_organic.py`、`build_horse.py` | 馬身的隱式曲面（照設定圖側面輪廓放樣）→ 取網格存成 `organic/horse.npz` → 骨架、蒙皮、鬃尾、鞍轡、步態、烘貼圖 |
| `preview_horse.py` | 不經 Blender 直接把馬身算成素色圖，並疊上設定圖輪廓比對 |
| `horse_armored.gltf`、`horse_armored.blend` | 披甲戰馬：和 `horse.gltf` 同一匹馬身、同一張馬身貼圖，換成面簾、頸甲、當胸、搭後、鞍與鞍韉、肚帶、韁繩、束尾；27 根骨頭（多了 `saddle`、`rein`），動作同 `horse.gltf`。鞍韉的布面是獨立物件 `SaddlePad`（和 `Saddle` 一樣掛在 `saddle` 骨；趙國、燕國戰馬也是），底下的馬身已經挖掉，關掉會看到洞。不含鬃毛（被頸甲蓋住） |
| `horse_riding.gltf`、`horse_riding.blend` | 趙國戰馬（胡服騎射的坐騎）：同一匹馬身和馬身貼圖，不披甲、留著鬃毛；鞍與鞍韉、肚帶、綴銅泡的攀胸、胸下的帶、頸帶、鞧帶與尻帶、垂飾、韁繩、尾巴偏下處紮三圈。骨頭和動作同披甲戰馬（27 根，含 `saddle`、`rein`） |
| `horse_yan.gltf`、`horse_yan.blend` | 燕國戰馬（北騎的坐騎）：同一匹馬身，毛色改成深褐、鬃毛不剪（披在頸左側）、額毛加長，所以馬身另烘一張貼圖 `HorseYan`。鞍具是趙國戰馬那一套，鞍橋加高，另加鞍韉四邊的羊毛、鞍兩側的皮障泥、攀胸下的五枚銅鈴、帶上的方銅牌與雲形垂飾（`YanTack`、`YanTailTie`，隨馬身蒙皮），鞍後橫綁的氈卷和兩側的皮鞍囊（`YanPack`，綁在 `body` 骨），以及一對馬鐙（`Stirrup.L/R`）。骨頭 29 根：趙國戰馬的 27 根加 `stirrup.L`、`stirrup.R`（原點在鞍側的掛點）。動作同其他的馬 |
| `horse_barding.py`、`horse_yan.py` | 三種騎乘馬的鞍具，以及披甲戰馬的馬甲；由 `build_horse.py` 在 `UNIT=armored`、`UNIT=riding`、`UNIT=yan` 時載入（`horse_yan.py` 只在 `UNIT=yan` 時接在後面） |
| `chariot.gltf`、`chariot.blend`、`build_chariot.py` | 戰車車體：車輿、軸、兩輪、輈與衡軛、轡繩；10 根骨頭，動作 `Rest`、`Roll`（輪子轉一圈，48 格循環，車輿微微顛動）。車輿 `Box` 有 27,120 面、上千根細條，藤編的內側襯著整片木板，從哪個方向都不透光。細條和輪輻直接減面會碎，所以 `.blend` 裡另有一套直接做成低面數的替代品（平常隱藏，掛在同樣的骨頭上，同一個位置只放一個），見下一列 |
| `che_bing.gltf`（＋`ji_che.bin`）、`che_bing.blend` | 車兵主檔：和戟兵同款的皮甲、皮冑，袍是米色；動作多了 `Drive`（御者執轡）、`Hold_Bow`、`Aim_Bow`。**不含武器、髮髻、箭箙** |
| `parts/box_near.gltf`、`parts/box_mid.gltf`、`parts/box_far.gltf` | 車輿的替代品：`Box_Near`（4,586 面，藤條微微鼓起）、`Box_Mid`（1,330 面，藤編只畫深淺）、`Box_Far`（526 面，平板）。實心的，外形和立柱的位置同 `Box`。這一列和下一列的座標都是所屬骨頭的區域座標 |
| `parts/wheel_near.gltf`、`parts/wheel_far.gltf`、`parts/axle_low.gltf`、`parts/pole_low.gltf` | 車輪的替代品 `Wheel_Near.L/.R`（每個 576 面）、`Wheel_Far.L/.R`（320 面），匯出檔是左輪，右輪轉 180 度就是；軸 `Axle_Low`（168 面）；輈和衡軛 `Pole_Low`（256 面） |
| `parts/crossbow_back.gltf`、`parts/jin_nu_back.gltf` | 斜揹在背後的輕弩、強弩（和手上那把同一份網格、同一張貼圖），座標是 `chest` 骨頭的區域座標 |
| `parts/scabbard_empty.gltf` | 拔出劍以後的空鞘，鞘口是開的，座標是 `scabbard` 骨頭的區域座標 |
| `parts/ruishi_scabbard.gltf` | 配上面那把劍的鞘（黑漆、銅鞘口和鞘尾、兩道朱繩；134 個三角面），位置和 `Scabbard` 一樣，鞘口是空的，座標是 `scabbard` 骨頭的區域座標 |
| `parts/hair_topknot.gltf`、`quiver.gltf`、`quiver_strap.gltf` | 車左弓手用的零件：束髮髮髻（取代皮冑）、背上的箭箙、箭箙背帶 |
| `nu_bing.gltf`、`gong_bing.gltf`、`chang_ji.gltf`、`dun_bing.gltf`、`qin_ruishi.gltf`、`zhong_qibing.gltf`、`zhao_qishe.gltf`、`qi_jiji.gltf`、`chu_xijia.gltf`、`qi_jiji_lan.gltf`、`han_jinnu.gltf`、`yan_beiqi.gltf`、`zhu_jiang.gltf`、`jiang_qibing.gltf`、`qin_ruishi_hei.gltf` | 灰綠袍系列十五個兵種的主檔（共用 `bu_zu.bin`），各含身體、甲、該兵種的零件和 `Head_A`。**不含武器** |
| `bu_zu.blend`、`bu_zu_units.json` | 灰綠袍系列的總檔：十五個兵種的全部零件和武器（含箭與弩矢）都在裡面，預設顯示長戟步兵，袍是灰綠的（齊、楚的換色材質 `qi_*`、`chu_*` 也在檔案裡，`UNIT=qi_jiji NOBAKE=1` 或 `UNIT=chu_xijia NOBAKE=1` 重建就會直接套上）；`bu_zu_units.json` 列出每個兵種用哪些物件。弩兵近戰用的 `Crossbow_Back`、`Jin_Nu_Back`、`Scabbard_Empty`、`Sword_Hand` 也在這個檔裡，平常隱藏，不列在清單中；秦銳士的 `Ruishi_Sword`、`Ruishi_Scabbard` 和給遊戲遠看用的簡化版 `Ruishi_Sword_Far`（46 面）、`Ruishi_Scabbard_Far`（28 面）也是 |
| `assemble_chariot.py`、`assemble_cavalry.py` | 把戰車＋馬＋乘員、騎兵＋披甲戰馬組在一起的示範（也是預覽圖的來源） |
| `make_lod.py` | 從匯出的 `.gltf` 產生 `lod/` 裡的三級低面數版本 |
| `pack_shared.py` | 把同系列主檔的 `.bin` 合併成共用的一個（不需要 Blender） |
| `soldier_core.py` | 共用核心：骨架、姿勢與動作、幾何工具、甲片、衣領、手、頭、劍、材質、展 UV、烘貼圖、匯出 |
| `build_wei_wuzu.py`、`build_ji_bing.py`、`build_bu_zu.py` | 各兵種自己的造型，建完後呼叫核心烘貼圖並輸出上面的檔。`build_ji_bing.py` 加 `UNIT=che` 就是車兵；`build_bu_zu.py` 一次建出灰綠袍系列十五個兵種（趙國胡服騎射的零件寫在 `zhao_parts.py`，齊國技擊的在 `qi_parts.py`，楚國犀甲兵的在 `chu_parts.py`，齊國技擊藍袍版的在 `qi_lan_parts.py`，韓國勁弩的在 `han_parts.py`，燕國北騎的在 `yan_parts.py`，主將、主將騎兵、秦銳士高辨識度版的在 `jiang_parts.py`，箭與弩矢在 `projectiles.py`） |
| `ruishi_sword.py` | 秦銳士的長劍與鞘：每一片直接寫座標的低面數模型，由 `build_bu_zu.py` 載入 |
| `build_organic.py` | 用隱式曲面雕出八種頭型、手臂、握拳的手、靴、護臂、穿草鞋的腳，並把人像對位成臉部貼圖，存成 `organic/*.npz` 和 `organic/face_*.png` |
| `face_variants.py` | 八種臉的參數表 `FACES`、臉部貼圖的加工（膚色、皺紋、鬚根、疤）、鬍鬚毛束 |
| `faces.json` | 每個兵種配哪三張臉，第一張是主檔裡預設的；建模、預覽和 LOD 都讀這個檔 |
| `preview_faces.py`、`faces_all.sh` | 只算臉的並排預覽（十幾秒）；平行重做八張臉 |
| `organic/scalp.npz` | 頭髮和髮髻用的固定顱形，改臉時頭髮不會跟著變 |
| `rebuild_people.sh` | 換過臉以後，平行重新匯出所有人物、重做 LOD、合併 `.bin`（衣甲貼圖沿用 `tex_cache/`；`LOD_ONLY=1` 只重做 LOD） |
| `check_poke.py`、`check_same.py`、`check_lod.py` | 三個檢查：臉和鬍鬚有沒有頂穿冑帽、臉以外的網格有沒有被動到、LOD 的表面離原檔多遠 |
| `faces_src/faces.png`、`faces_clean.png` | 三張臉的人像來源圖；後者把左邊那張臉頰上的帽繩修掉，貼圖用這張 |
| `refs/` | 各兵種的設定圖 |
| `dims.py` | 共用的人體尺寸（肩、肘、腕、髖、膝、踝、頭、握點） |
| `sdf_tools.py` | 隱式曲面工具（基本形狀、平滑聯集、雜訊、marching cubes） |
| `preview_organic.py` | 單獨預覽 `organic/*.npz` |
| `render_views.py` | 算三視圖和姿勢預覽圖（`BLEND=ji_bing.blend` 或 `GLB=ji_bing.gltf` 指定檔案，`lod/` 裡的檔也可以） |

## 組件怎麼用

**臉**：八種臉都綁在同一副骨架上（骨頭名稱和主檔完全相同），頭和頸是蒙皮，轉頭時頸部不會裂開。顱頂八張都一樣，所以冑、帽、髮髻可以共用；臉長、顴骨、下顎、胖瘦、眼、眉、鼻、唇都不同。貼圖來自 `faces_src/` 的三張人像：用眼角、眉、鼻翼、嘴角、下巴等特徵點把人像對到頭模的正面，後五張是兩張人像對齊後混合或左右翻面，再換膚色、加皺紋和鬚根。鬍鬚是立體的：薄薄一層底，上面幾千根毛束。

| 物件 | 樣子 |
|---|---|
| `Head_A` | 年輕、鵝蛋臉、厚唇、沒有鬍鬚（人像左） |
| `Head_B` | 清瘦、凹頰、八字短髭、左頰一道疤（人像中） |
| `Head_C` | 國字臉、寬下巴、闊嘴、滿臉鬍渣（人像右） |
| `Head_D` | 圓臉壯漢、蒜頭鼻、臉色紅、絡腮鬍 |
| `Head_E` | 老兵：長臉、皺紋、花白的垂髭和山羊鬍 |
| `Head_F` | 少年兵：短圓臉、大眼、白淨 |
| `Head_G` | 寬顴、細長吊眼、曬得黑、兩撇細髭和一撮下巴鬚 |
| `Head_H` | 長方臉、高鼻、劍眉、及胸的長髯；只給主將用 |

每個兵種配三張（`faces.json`），第一張是主檔裡預設的。想換就改這個檔再重跑，或直接用 `heads/` 裡任何一張：

| 兵種 | 臉 |
|---|---|
| 魏武卒 | C、B、E |
| 戟兵 | G、A、D |
| 車兵 | E、B、F |
| 弩兵 | A、E、G |
| 弓兵 | F、C、B |
| 長戟步兵 | C、A、G |
| 盾兵 | D、B、A |
| 秦國銳士 | C、E、A |
| 重騎兵 | G、D、A |
| 趙國胡服騎射 | G、F、E |
| 齊國技擊 | D、A、B |
| 楚國犀甲兵 | C、E、D |
| 齊國技擊（藍袍版） | B、F、D |
| 韓國勁弩 | E、F、C |
| 燕國北騎 | D、G、E |
| 主將 | H、B、E |
| 主將騎兵 | B、C、G |
| 秦國銳士（高辨識度版） | B、G、C |

換臉的做法是把主檔裡的 `Head_*` 網格拿掉（或隱藏），再把 `heads/head_b.gltf` 的網格綁到主檔的骨架上。在 Unity 裡就是把那張臉的 `SkinnedMeshRenderer` 的 `bones` 依名稱對到主檔的骨頭、`rootBone` 指到 `hips`。兜鍪是另一個物件（`Helmet`，掛在 `head` 骨頭上），八張臉共用。

**武器**：每把武器是一個不帶骨架的獨立網格，各有自己的貼圖。放到對應骨頭底下、位移和旋轉歸零就會對位：

| 武器 | 掛在 | 說明 |
|---|---|---|
| 戈 | `prop.L` | 魏武卒 `Stand_Ready`、`Strike_Ge` 的左手握法就是配這把 |
| 戟 | `prop.R` | 戟兵 `Stand_Ready`（右手拄戟）、`Strike_Ji` 配這把 |
| 弩 | `prop.R` | 魏武卒 `Stand_Ready` 的右手提弩 |
| 鞘中劍 | `scabbard` | 劍鞘本身留在主檔裡 |
| 拔出的劍 | `prop.L` 或 `prop.R` | 握把中心在原點 |

| 弓 | `prop.L` | 弓兵 `Stand_Ready`、`Aim_Bow`，車兵 `Hold_Bow`、`Aim_Bow`，胡服騎射和燕國北騎 `Stand_Ready`、`Aim_Bow`、`Ride`、`Ride_Aim_Bow` |
| 輕弩、強弩 | `prop.R` | 弩兵、韓國勁弩的 `Stand_Ready`（右手提弩）、`Aim_Crossbow` |
| 長戟、長柄戈、矛、十字戟、鉞戟、短戟、纓矛、長鈹 | `prop.R` | 長戟步兵、盾兵、重騎兵、齊國技擊（兩版）、楚國犀甲兵、主將、主將騎兵、秦銳士高辨識度版的 `Stand_Ready`（右手拄地）和各自的揮擊動作；矛和纓矛也配 `Ride`、`Ride_Thrust` |
| 長銅劍 | `prop.R` | 秦銳士 `Stand_Ready`（劍尖朝下）、`Slash` |
| 大盾 | `prop.L` | 盾兵的左手；盾兵的動作都帶著持盾的左臂 |

`prop.L` / `prop.R` 是手掌裡的握點骨頭，換別的武器也是掛在這兩根上。

**灰綠袍系列的零件**：十五個兵種是同一副身體（灰綠麻袍、紅繩編綴的暗紅漆皮甲、腰帶、寬褲、劍鞘）加上不同的零件；趙國胡服騎射連身甲也換掉（整片皮甲取代編綴甲）；齊國技擊（兩版）、楚國犀甲兵的身體和甲沿用同一份網格，只換顏色（見表格下面）。零件都是主檔裡的獨立物件，要混搭就從 `bu_zu.blend` 或別的主檔拿：

| 零件 | 掛在 | 弩兵 | 弓兵 | 長戟 | 盾兵 | 銳士 | 重騎 | 趙騎 | 齊技 | 楚犀 | 齊藍 |
|---|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| `Hair`（頭巾、髮髻、髮簪） | `head` | ● | ● | | | | | | | | |
| `Helmet`（冑、護頸甲片、護耳） | `head` | | | ● | ● | ● | ● | | ● | ● | |
| `Pauldron.L/R`（披膊） | `pauldron` | | | ● | ● | ● | ● | | ● | ● | 左 |
| `Quiver`（箭箙，掛在右後腰） | `hips` | ● | ● | | | | ● | ● | ● | | ● |
| `Quiver_Strap`（斜背帶） | 半硬，同身甲 | ● | ● | | | | | | ● | | ● |
| `Tasset.L/R`、`Flap_Front/Back`（短甲裙） | `tasset`、`flap_*` | ● | ● | ● | ● | | ● | | ● | | |
| `QinTasset.L/R`、`QinFlap_Front/Back`（及膝長甲裙） | 同上 | | | | | ● | | | | ● | |
| `QinCollar`（盆領）、`QinBrow`（冑的額飾） | `chest`、`head` | | | | | ● | | | | | |
| `QinBracer.L/R`（護臂） | 蒙皮 | | | | | ● | ● | ● | | ● | ● |
| `QinGreave.L/R`（脛甲） | `shin` | | | | | ● | | | | ● | |
| `Wrap.L/R`（行縢）、`Foot.L/R`（草鞋） | 蒙皮 | ● | ● | ● | ● | ● | | | ● | ● | ● |
| `CavBoot.L/R`（長靴） | 蒙皮 | | | | | | ● | ● | | | |
| `CavBowcase`（左腰的弓囊和弓） | `hips` | | | | | | ● | | | | |
| `Torso_Chest`、`Torso_Abdomen`（編綴的身甲） | 半硬 | ● | ● | ● | ● | ● | ● | | ● | ● | ● |
| `ZhaoTorso`（袍的肩領、整片皮甲、交叉背帶；取代上一列） | 半硬 | | | | | | | ● | | | |
| `ZhaoCap`（毛邊皮帽、護耳、護頸、腦後的繫帶） | `head` | | | | | | | ● | | | |
| `ZhaoSkirt.L/R`、`ZhaoFlap_Front/Back`（及膝的袍襬，前後開衩） | `tasset`、`flap_*` | | | | | | | ● | | | |
| `JijiPlume`（盔頂的銅管與雉尾） | `head` | | | | | | | | ● | | |
| `JijiPouch`（右前腰的皮囊） | `hips` | | | | | | | | ● | | |
| `JijiBow`（背在背後的弓，上梢在右肩後、下梢在左臀後） | `quiver` | | | | | | | | ● | | |
| `ChuCrest`（冑上的朱漆脊與火焰形額飾）、`ChuAntlers`（鹿角）、`ChuPlume`（盔頂的朱紅長羽） | `head` | | | | | | | | | ● | |
| `ChuCollar`（立起來的朱漆盆領） | `chest` | | | | | | | | | ● | |
| `ChuSpaulder.L/R`（蓋在披膊上的大片漆甲，朱漆雲紋、鎏金邊） | `shoulder` | | | | | | | | | ● | |
| `ChuSash`（朱紅腰帶與鎏金圓帶扣） | `hips` | | | | | | | | | ● | |
| `JijiLanHair`（束髮、髮髻、髮笄，絳紅頭帶在腦後打結） | `head` | | | | | | | | | | ● |
| `JijiLanCrown`（套在髮髻外的黑漆小冠、插羽的銅管與白絨） | `head` | | | | | | | | | | ● |
| `JijiLanTails`（兩根長雉尾，獨立零件，可以不放） | `head` | | | | | | | | | | ● |
| `JijiLanSash`（織紋腰帶、圓形銅帶扣、垂在右前的兩條紅帶） | `hips` | | | | | | | | | | ● |
| `JijiLanSkirt.L/R`、`JijiLanFlap_Front/Back`（及膝的袍襬，滾紅邊，前後開衩） | `tasset`、`flap_*` | | | | | | | | | | ● |

**後來加的五個兵種**（上表沒有列，免得太寬）：身體、編綴的身甲、腰帶、寬褲、劍鞘同樣沿用，各自用到的共用零件和新零件如下。

| 兵種 | 沿用的零件 | 不用的 | 武器 | 換色 |
|---|---|---|---|---|
| 韓國勁弩 `han_jinnu` | `Pauldron.L/R`、`QinBracer.L/R`、`Quiver_Strap`（斜背帶）、`Tasset`、`Flap`、`Wrap` | `Foot`（換成皮履） | `Jin_Nu` | `han` |
| 燕國北騎 `yan_beiqi` | `QinBracer.L/R`、`CavBoot.L/R`、`Quiver` | `Tasset`、`Flap`、`Quiver_Strap`、`Foot`、`Wrap` | `Bow` | `yan` |
| 主將 `zhu_jiang` | `Helmet`、`Pauldron.L/R`、`QinBracer.L/R`、`CavBoot.L/R`、`Tasset`、`Flap` | `Foot`、`Wrap` | `Mao_Ying` | `jiang` |
| 主將騎兵 `jiang_qibing` | `Helmet`、`Pauldron.L/R`、`QinBracer.L/R`、`CavBoot.L/R`、`CavBowcase`、`Quiver`、`Tasset`、`Flap`、`JiangScarf` | `Quiver_Strap`、`Foot`、`Wrap` | `Mao_Ying` | `weiqi` |
| 秦國銳士（高辨識度版） `qin_ruishi_hei` | `Pauldron.L/R`、`QinBracer.L/R`、`Tasset`、`Flap`、`Wrap`、`JinnuShoe.L/R` | `Foot` | `Pi_Chang` | `hei` |

| 新零件 | 掛在 | 兵種 |
|---|---|---|
| `JinnuCap`（平頂皮弁：四片縫合的帽身、釘銅泡的帽箍、護耳、護頸、頷下的繫繩） | `head` | 韓 |
| `JinnuGuard`（左胸的皮護，拉弦時護住胸口） | 半硬（同身甲） | 韓 |
| `JinnuSash`（赭紅腰帶外加皮帶、帶扣，右前掛著上弦用的銅腰鉤） | `hips` | 韓 |
| `JinnuQuiver`（右後腰的盒形箭箙：皮面、銅包角，插著弩矢） | `hips` | 韓 |
| `JinnuShoe.L/R`（皮履，取代草鞋） | 蒙皮 | 韓、秦銳士新版 |
| `YanCap`（尖頂皮帽：四片縫合、額前兩層厚毛皮、護耳與護頸滾毛邊、腦後兩條皮繩） | `head` | 燕 |
| `YanFur`（毛領、兩個袖籠的毛邊） | `chest` | 燕 |
| `YanBelt`（甲下緣的一圈毛、釘圓銅牌的皮帶、右前的皮囊） | `hips` | 燕 |
| `YanSkirt.L/R`、`YanFlap_Front/Back`（及膝的袍襬，下緣和前襟滾毛邊，前後開衩） | `tasset`、`flap_*` | 燕 |
| `YanCuff.L/R`、`YanBootFur.L/R`（護臂兩端和靴口的毛邊） | `forearm`、`shin` | 燕 |
| `JiangCrest`（金額帶、額前嵌玉的尖形金飾、兩側各三片金葉的翼形飾、冑頂的銅管與往腦後甩的紅纓） | `head` | 主將 |
| `JiangTails`（兩根長雉尾，獨立零件，可以不放） | `head` | 主將 |
| `JiangScarf`（紅領巾：繞頸一圈、喉前打結、垂一片三角巾） | `chest` | 主將、主將騎兵 |
| `JiangCape`（紅披風，金緣，垂到小腿；兩條肩帶繞過肩頭、各用一枚金扣別在胸前） | 蒙皮（上半跟軀幹，腰以下漸變到 `flap_back`） | 主將 |
| `JiangBeast.L/R`（披膊上的金獸首：顱、吻、眉、耳、獠牙、鬃，眼嵌玉） | `pauldron` | 主將 |
| `JiangBelt`（紅腰帶、皮帶、玉璧帶扣、兩條紅綬） | `hips` | 主將 |
| `JiangJade`（劍的玉首與玉格、鞘上的兩道金箍；套在共用的劍和鞘外面） | `scabbard` | 主將 |
| `JiangCuff`（左護臂的三道金箍） | `forearm.L` | 主將 |
| `WeiqiTassel`（冑頂的紅纓） | `head` | 主將騎兵 |
| `WeiqiBelt`（紅腰帶、皮帶、帶扣、右前的銅腰牌） | `hips` | 主將騎兵 |
| `RuishiHair`（束髮、髮髻、髮笄，不戴頭巾） | `head` | 秦銳士新版 |
| `RuishiCollar`（高立領，喉前開口） | `chest` | 秦銳士新版 |
| `RuishiBelt`（纏兩道的皮帶、帶扣、帶尾、右側的皮囊） | `hips` | 秦銳士新版 |
| `RuishiWrap.L/R`（綁腿外交叉的寬皮條） | 蒙皮 | 秦銳士新版 |

**換色版**：齊國技擊、楚國犀甲兵的身體和甲與長戟步兵是同一份網格、同一組 UV，只是材質換掉。齊國換成 `QiBody`、`QiArmor`：底色貼圖另烘一張（絳紅的袍、藍灰的領與下襬、玄色的褲），粗糙度和法線直接用 `BzBody`、`BzArmor` 那兩張。楚國換成 `ChuBody`、`ChuArmor`、`ChuHeavy`、`ChuQin`（黑漆甲片、鎏金包邊、朱紅的袍、玄色的褲，胸背有朱漆雲紋）：漆面比皮甲亮、包邊是金屬，所以底色和粗糙度／金屬兩張都重烘，只有法線沿用。齊國藍袍版換成 `LanBody`、`LanArmor`（靛藍的袍、絳紅的領與下襬、藏青的褲，只重烘底色）；它的右袖和右肩是絳紅的，所以所有兵種的右袖、右肩現在都用獨立的材質 `robe_alt`（其他兵種和 `robe` 同色，看不出差別）。換色用的材質（`qi_*`、`chu_*`、`lan_*`）都標成保留，會存在 `bu_zu.blend` 裡。韓國換成 `HanBody`、`HanArmor`、`HanHeavy`、`HanQin`（藍灰的袍、赭紅的領與下襬、深灰的褲、灰色行縢、褐色皮甲片配深色編繩）；燕國換成 `YanBody`、`YanArmor`（深灰的袍、玄色的褲）；主將、主將騎兵、秦銳士高辨識度版都是黑漆甲配朱繩，冑、披膊、護臂、長靴共用 `JiangHeavy`、`JiangQin`、`JiangCav`，身體和身甲各自一組：`JiangBody`、`JiangArmor`（玄袖、朱襬、織金的緣）、`WeiqiBody`、`WeiqiArmor`（暗紅袖、玄襬、朱緣）、`HeiBody`、`HeiArmor`（全身玄色、黑綁腿）。這些都只重烘底色。為了讓袖和襬能分開換色，甲裙下露出的那一截袍襬現在用獨立的材質 `robe_sk`（其他兵種裡它和 `robe` 同色，貼圖不變）。要再做別國的配色，在 `build_bu_zu.py` 的 `core.PALETTES` 加一組材質對照就好（`kinds=('color', 'orm')` 表示連粗糙度一起重烘）。

**弩兵改用劍**：被近身時把弩揹到背後、拔劍。弩兵關掉 `Crossbow`、`Sword`、`Scabbard`，打開 `Crossbow_Back`（`chest` 骨）、`Scabbard_Empty`（`scabbard` 骨）和 `Sword_Hand`（`prop.R` 骨，就是腰上那把劍；用匯出檔時把 `weapons/sword.gltf` 掛到 `prop.R`）；韓國勁弩把 `Crossbow_Back` 換成 `Jin_Nu_Back`。弩首朝右肩、弩尾朝左胯，讓開右後腰的箭箙；站、走、跑、舉手、蹲、受擊、倒地都量過，不會碰到身體、甲、箭箙和手臂。遊戲轉檔 `tools/models/build_units.py` 會把 `Crossbow`、`Jin_Nu` 的纏繩和弩身分開減面，背上這兩件要一起列進去，不然弩臂會被減光。

![弩兵和勁弩揹弩拔劍](previews/nu_bing_melee.jpg)

**戰車**：`chariot.gltf` 的骨架上有五根用來對位的骨頭。把人物骨架的原點放到 `seat.L`（車左弓手）、`seat.C`（御者）、`seat.R`（車右戟兵）上，把 `horse.gltf` 的原點放到 `hitch.L`、`hitch.R` 上就會對齊：軛剛好架在馬的頸根，轡繩末端剛好在御者 `Drive` 姿勢的兩手。三名乘員都用 `che_bing.gltf`：車右戴冑、掛戟（`Stand_Ready`）；御者戴冑、不拿武器（`Drive`）；車左把 `Helmet` 換成 `parts/hair_topknot.gltf`，加上 `parts/quiver.gltf`、`quiver_strap.gltf`，左手掛弓（`Hold_Bow`）。`wheel.L`、`wheel.R` 繞車軸轉，`body` 可以做顛簸。

**騎兵**：`zhong_qibing.gltf` 的 `Ride`、`Ride_Thrust` 是騎姿，這兩個動作裡骨架原點就是鞍上的坐點。把騎兵骨架掛到 `horse_armored.gltf` 的 `saddle` 骨頭底下（位移和旋轉歸零）就會坐在鞍上並跟著馬身起伏；再把馬的 `rein` 骨頭（韁繩末端，平常搭在鞍前）移到騎兵的 `prop.L`，韁繩就會接到他的左手。右手是矛（`prop.R`）。

`zhao_qishe.gltf` 配 `horse_riding.gltf` 的做法相同，只是他左手拿弓：`Ride` 時把 `rein` 移到 `prop.R`（右手執韁）；`Ride_Aim_Bow` 是放開韁繩開弓，`rein` 留在原位不動，韁繩就搭在鞍前。兩種騎兵和兩種騎乘馬的 `saddle`、`rein` 位置一樣，可以互換。

`yan_beiqi.gltf` 配 `horse_yan.gltf` 也一樣（動作和胡服騎射相同）。燕馬多了馬鐙：`stirrup.L`、`stirrup.R` 兩根骨頭的原點在鞍側的掛點，踏板在骨頭原點的下外方約 0.50 公尺（模型座標：往外 0.10、往後 0.01、往下 0.49）。沒有騎者時它垂在馬腹旁；上馬後把骨頭繞原點轉向騎者的腳底，距離不合就沿那個方向伸縮（`assemble_cavalry.py` 的 `TEAM=yan` 有示範，踏板位置是由 `Stirrup.L/R` 網格最低的一圈點取的）。`zhu_jiang.gltf`、`jiang_qibing.gltf` 的 `Ride`、`Ride_Thrust` 和重騎兵相同（右手持矛、左手 `prop.L` 執韁），配 `horse_riding.gltf` 或 `horse_armored.gltf` 都可以；主將的披風下半截跟著 `flap_back`，騎姿時搭在馬臀上。

## 結構

- 座標：Z 向上，角色面向 -Y，單位公尺。Rest pose 是 T-pose。身高約 1.73 m（不含盔）。匯出的 glTF 依慣例是 Y 向上（武器例外，見上）。
- 人物 36 根骨頭。原檔的三角面數（含一張臉）：魏武卒約 24 萬，戟兵、車兵約 20 萬，灰綠袍系列 21–24 萬；臉每張約 6.1 萬，有鬍鬚的最多 15.5 萬（毛束），戈 2,520、弩 2,172、劍 1,480、大盾 14,744、其餘兵器約 1,000–2,600。戰車 3.7 萬。低面數版本見下面。
- 硬質部位（盔、披膊、甲裙、箭箙、劍鞘）各自以 bone parent 綁在一根骨頭上。
- 身甲（`Torso_Chest`、`Torso_Abdomen`）和貼身的箭箙背帶是「半硬」的：每一片甲片整片跟著骨頭動、本身不變形，但各排的權重依高度在 `hips`、`spine`、`chest` 之間漸變，彎腰、扭腰時甲片一排排互相滑動，胸甲和腹甲之間不會張開。披甲戰馬的當胸、搭後也是同樣做法，下半截一半跟著 `f_upper`、`h_thigh`（前後腿的上段）。
- 皮膚、衣袖、褲、靴、臉共 20 個物件用 Armature 蒙皮；物件依肢段分開，但關節兩側共用同一圈頂點的權重，彎曲時不會裂開。
- 手臂：`UpperArm`、`Pauldron`（披膊）、`Forearm`（含護臂）、`Hand`、`Fingers`、`Thumb`，左右各一（`.L` / `.R`），對應骨頭 `upper_arm`、`pauldron`、`forearm`、`hand`、`fingers`、`thumb`。
- 腿：`Thigh`、`Tasset`（髀褌，跟著大腿動）、`Shin`、`Foot`，左右各一。
- 軀幹：`hips`、`spine`、`chest`、`neck`、`head`，另有 `plume`、`flap_front`、`flap_back`、`quiver`、`scabbard`、`bag` 可做次要擺動。

## 動作

| 動作 | 內容 | 影格 |
|---|---|---|
| `Idle` | 手放下的站姿（單一姿勢） | 1 |
| `Arms_Raise` | 舉手：手放下 → 側平舉 → 雙手高舉 | 1–24 |
| `Arms_Level` | 平舉手：手放下 → 側平舉 | 1–20 |
| `Arms_Front` | 平舉手：手放下 → 前平舉 | 1–20 |
| `Arms_Down` | 手放下：高舉 → 側平舉 → 放下 | 1–24 |
| `Crouch` | 蹲下：站姿 → 深蹲，腳掌貼地 | 1–24 |
| `Walk` | 原地走。第 33 格和第 1 格相同，循環時播 1–32。上半身沿用 `Stand_Ready` 的持械姿勢，空著的手前後擺；長柄的鐏碰到地面時，兵器會在手裡往上滑（`prop.R` 有位移），不會穿進地面 | 1–33 |
| `Run` | 原地跑。第 21 格和第 1 格相同，循環時播 1–20 | 1–21 |
| `Hit` | 受擊：上身後仰、屈膝退半步再站回來 | 1–18 |
| `Death` | 倒地：先受擊，膝蓋發軟跪下（約第 17 格），再往前趴倒（頭朝 −Y，腳大致留在原地），32 格之後不動。兵器在第 14–28 格之間脫手，最後平躺在手邊的地上（動的是 `prop.L`／`prop.R`，掛在上面的武器會跟著走）；劍鞘順著腿貼在身側 | 1–40 |
| `Stand_Ready` | 設定圖的站姿：魏武卒持戈提弩，戟兵右手拄戟，其餘兵種各自拿著自己的武器 | 1 |
| `Strike_Ge`（魏武卒、盾兵）/ `Strike_Ji`（戟兵、車兵、長戟步兵、齊國技擊兩版、楚國犀甲兵、秦銳士高辨識度版）/ `Strike_Spear`（重騎兵、主將、主將騎兵）/ `Slash`（秦銳士） | 單手揮擊，示範用 | 1–32 |
| `Aim_Crossbow`（弩兵、韓國勁弩） | 提弩 → 端平瞄準 | 1–30 |
| `Aim_Bow`（弓兵、車兵、胡服騎射） | 持弓 → 開弓瞄準 | 1–30 |
| `Hold_Bow`、`Drive`（車兵） | 車左持弓的站姿；御者雙手執轡 | 1 |
| `Ride`、`Ride_Thrust`（重騎兵） | 騎姿（右手立矛、左手執韁）；騎在馬上往前刺 | 1；1–30 |
| `Ride`、`Ride_Aim_Bow`（胡服騎射） | 騎姿（左手提弓、右手執韁）；放開韁繩，上身轉向左前方開弓 | 1；1–30 |
| `TPose` | 綁定姿勢 | 1 |

手臂高舉時披膊只跟一半，不會插進兜鍪。蹲下時前後甲裙和髀褌會跟著大腿抬起。

## 貼圖

材質是烘好的貼圖，每組各有底色、ORM（G = 粗糙度、B = 金屬度）和切線空間法線三張 JPEG，放在 `textures/`，檔名是 `<材質名>_color.jpg`、`_orm.jpg`、`_normal.jpg`。材質名在所有檔案裡都一樣，進引擎後同名的材質就是同一份，建一次就好：

| 材質 | 尺寸 | 範圍 |
|---|---|---|
| `Head_A` … `Head_H` | 2048 | 各一張臉（所有人物共用）；鬍鬚的毛束全部疊在貼圖右緣同一條上 |
| `Sword` | 1024 | 劍（所有人物共用） |
| `WeiBody` | 2048 | 魏武卒：手臂、手、衣袖、褲、靴、腰帶 |
| `WeiArmor` | 4096 | 魏武卒：胸甲、深衣的肩領、披膊、髀褌、前後甲裙、箭箙背帶 |
| `WeiGear` | 2048 | 魏武卒：兜鍪、盔纓、箭箙、劍鞘、乾糧袋 |
| `WeiGe`、`WeiCrossbow` | 2048 | 戈、弩 |
| `JiBody` | 2048 | 戟兵：手、袖、前臂纏布、褲、綁腿、鞋、腰帶 |
| `JiArmor` | 4096 | 戟兵：皮甲、袍的肩領、披膊、裙甲 |
| `JiGear` | 2048 | 戟兵：皮冑、劍鞘、乾糧袋 |
| `Ji` | 2048 | 戟 |
| `CheBody` / `CheArmor` / `CheGear` | 2048 / 4096 / 2048 | 車兵：範圍同戟兵；`CheGear` 另含髮髻、箭箙和背帶 |
| `Bow` | 1024 | 弓（車左和弓兵共用） |
| `BzBody` | 2048 | 灰綠袍系列：手、袖、束腕、褲、行縢、草鞋、腰帶 |
| `BzArmor` | 4096 | 胸甲、袍的肩領、短甲裙 |
| `BzGear` | 2048 | 頭巾與髮髻、箭箙和背帶、劍鞘 |
| `BzHeavy` | 2048 | 冑、披膊 |
| `BzQin` | 2048 | 秦銳士的盆領、長甲裙、護臂、脛甲、額飾 |
| `BzCav` | 2048 | 重騎兵的長靴、弓囊（長靴胡服騎射也用） |
| `BzZhao` | 4096 | 趙國胡服騎射：皮帽、袍的肩領與皮甲、袍襬 |
| `QiBody` / `QiArmor` | 2048 / 4096 | 齊國技擊的換色版：**只有底色一張**，粗糙度和法線用 `BzBody`、`BzArmor` 的 |
| `BzJiji` | 1024 | 齊國技擊：盔頂的羽、腰囊、背後的弓 |
| `ChuBody` / `ChuArmor` / `ChuHeavy` / `ChuQin` | 2048 / 4096 / 2048 / 2048 | 楚國犀甲兵的換色版：底色和粗糙度／金屬各一張，法線用 `BzBody`、`BzArmor`、`BzHeavy`、`BzQin` 的 |
| `BzChu` | 2048 | 楚國犀甲兵：額飾、鹿角、長羽、盆領、肩上的漆甲、腰帶 |
| `LanBody` / `LanArmor` | 2048 / 4096 | 齊國技擊藍袍版的換色版：只有底色一張，粗糙度和法線用 `BzBody`、`BzArmor` 的 |
| `BzJijiLan` | 2048 | 齊國技擊藍袍版：束髮與頭帶、小冠、雉尾、腰帶、袍襬 |
| `HanBody` / `HanArmor` / `HanHeavy` / `HanQin` | 2048 / 4096 / 2048 / 2048 | 韓國勁弩的換色版：只有底色一張，粗糙度和法線用 `Bz*` 的 |
| `BzJinnu` | 2048 | 韓國勁弩：皮弁、胸前皮護、腰帶與腰鉤、盒形箭箙、皮履（皮履秦銳士新版也用） |
| `YanBody` / `YanArmor` | 2048 / 4096 | 燕國北騎的換色版：只有底色一張 |
| `BzYan` | 2048 | 燕國北騎：皮帽、毛領、腰帶與皮囊、袍襬、護臂與靴口的毛邊 |
| `JiangHeavy` / `JiangQin` / `JiangCav` | 2048 / 2048 / 2048 | 黑漆甲的冑與披膊、護臂、黑長靴的底色；主將、主將騎兵、秦銳士新版共用 |
| `JiangBody` / `JiangArmor`、`WeiqiBody` / `WeiqiArmor`、`HeiBody` / `HeiArmor` | 2048 / 4096 | 主將、主將騎兵、秦銳士新版各自的身體與身甲底色 |
| `BzJiang` | 4096 | 主將：冑飾與紅纓、雉尾、領巾、披風、獸首、腰帶、玉首玉格、金箍 |
| `BzWeiqi` / `BzRuishi` | 1024 / 2048 | 主將騎兵的紅纓、腰帶、腰牌；秦銳士新版的髮髻、立領、皮帶、綁腿皮條 |
| `BzJinNu` / `BzMaoYing` / `BzPiChang` | 1024 / 1024 / 1024 | 強弩；纓矛；長鈹 |
| `BzRuishiJian` / `BzRuishiQiao` | 1024 / 1024 | 秦銳士的雙手長劍；它的鞘 |
| `BzJiCross` / `BzJiYue` / `BzJiDuan` / `BzArrow` | 1024 / 1024 / 1024 / 512 | 十字戟；鉞戟；短戟；箭與弩矢 |
| `BzPole`、`BzShield`、`BzCrossbow` | 2048 / 2048 / 1024 | 長戟、長柄戈、矛、長劍共用一張；大盾；輕弩 |
| `ChariotBox` / `ChariotRun` | 4096 / 2048 | 車輿；軸、輪、輈、衡軛、轡繩 |
| `ChariotNear` / `ChariotFar` | 1024 / 1024 | 戰車的低面數替代品：近看的 `Box_Near`、`Wheel_Near`；其餘的 |
| `Horse` | 4096 | 馬身、鬃、尾（戰馬、披甲戰馬、趙國戰馬共用） |
| `HorseYan` / `HorseYanTack` | 4096 / 2048 | 燕國戰馬：深色的馬身與長鬃；鞍具、行囊、銅鈴、馬鐙 |
| `HorseTack` | 2048 | 戰馬的挽具與轡頭 |
| `HorseArmor` / `HorseSaddle` | 4096 / 2048 | 披甲戰馬：面簾、頸甲、當胸、搭後；鞍、鞍韉、轡頭、韁繩、束尾 |
| `HorseRide` | 2048 | 趙國戰馬：鞍、鞍韉、轡頭、攀胸、鞧帶、銅泡、韁繩、束尾 |

`.blend` 保留原本的程序化材質（磨損、銅鏽、麻布織紋、漆面、縫隙陰影，臉則是人像貼圖），要改質感就改那裡再重烘。

## 低面數版本

`lod/` 裡每個人物、馬和戰車各有三級，另外八張臉、髮髻、大盾也有（給換臉、換零件用）。骨架、骨頭名稱、動作、材質和貼圖都和原檔相同，引擎裡依距離切換網格即可。

| | 原檔 | LOD1（中距離） | LOD2（遠） | LOD3（大部隊遠景） |
|---|--:|--:|--:|--:|
| 魏武卒 | 240,563 | 57,543 | 16,083 | 6,108 |
| 戟兵、車兵 | 211,587–219,005 | 33,286–33,288 | 11,251 | 4,612 |
| 弩兵、弓兵 | 244,118 | 49,364 | 14,591 | 5,211 |
| 長戟步兵、盾兵 | 225,837–298,757 | 47,858–49,393 | 14,172–14,577 | 5,080–5,187 |
| 秦國銳士 | 243,667 | 54,855 | 17,144 | 6,009 |
| 重騎兵 | 229,491 | 46,078 | 14,223 | 5,059 |
| 趙國胡服騎射 | 251,759 | 47,603 | 10,545 | 4,222 |
| 齊國技擊 | 305,949 | 50,889 | 15,802 | 5,781 |
| 楚國犀甲兵 | 257,433 | 56,677 | 17,847 | 6,672 |
| 齊國技擊（藍袍版） | 287,465 | 52,424 | 16,681 | 6,800 |
| 韓國勁弩 | 243,999 | 45,980 | 14,086 | 5,512 |
| 燕國北騎 | 417,861 | 106,857 | 14,148 | 5,596 |
| 主將 | 348,467 | 53,364 | 17,419 | 7,377 |
| 主將騎兵 | 235,306 | 47,568 | 15,152 | 5,463 |
| 秦國銳士（高辨識度版） | 251,833 | 49,492 | 14,610 | 5,636 |
| 戰馬 | 104,002 | 20,163 | 9,516 | 2,112 |
| 披甲戰馬 | 173,693 | 56,333 | 14,884 | 4,127 |
| 趙國戰馬 | 116,913 | 21,611 | 10,101 | 2,406 |
| 燕國戰馬 | 154,699 | 42,327 | 11,855 | 3,356 |
| 戰車 | 36,506 | 11,608 | 7,654 | 5,504 |
| 臉（每張） | 60,951–155,391 | 10,359–11,894 | 2,741–3,147 | 731–838 |

數字是三角面數，人物含一張臉、不含武器。做法是把釘、繩結等小零件依大小拿掉，其餘用 Decimate 減面，每減一件就量它的表面離原檔多遠，超過該級的容許值就少減一點；鬍鬚的毛束也拿掉，只留底下那層；每片甲片至少保留一個薄盒子，LOD3 只留正反兩面。甲片的縫隙、釘、編繩的細節原本就烘在法線和底色貼圖裡，所以遠看差別不大。武器本來就只有一兩千面，沒有另外做。

## 重新產生

```bash
blender -b -P build_wei_wuzu.py
blender -b -P build_ji_bing.py      # 臉和劍的貼圖直接用 tex_cache/ 裡魏武卒烘好的, 所以要先跑過上面那支
UNIT=che blender -b -P build_ji_bing.py      # 車兵 (連同弓、髮髻、箭箙)
blender -b -P build_bu_zu.py        # 灰綠袍系列十五個兵種和它們的武器、箭與弩矢; 弓的貼圖用車兵烘好的
blender -b -P build_horse.py
UNIT=armored blender -b -P build_horse.py    # 披甲戰馬; 馬身貼圖用上面那支烘好的
UNIT=riding blender -b -P build_horse.py     # 趙國戰馬; 馬身貼圖同上
UNIT=yan blender -b -P build_horse.py        # 燕國戰馬; 深色馬身自己烘一張
blender -b -P build_chariot.py
blender -b -P make_lod.py           # lod/ 裡的三級低面數版本 (讀上面匯出的 .gltf)
python pack_shared.py               # 同系列的主檔合併成共用的 .bin; 要在 make_lod.py 之後跑
blender -b -P assemble_chariot.py   # 組合示範 -> chariot_team.blend (不進版控)
blender -b -P assemble_cavalry.py   # 組合示範 -> cavalry_team.blend (不進版控)
TEAM=zhao blender -b -P assemble_cavalry.py  # 胡服騎射上馬 -> zhao_team.blend (不進版控)
TEAM=yan blender -b -P assemble_cavalry.py   # 燕國北騎上馬 (含馬鐙對位) -> yan_team.blend (不進版控); TEAM=jiang / TEAM=weiqi 是主將、主將騎兵
```

沒有安裝 Blender 時，也可以用 Python 3.13 加 `pip install bpy==5.3.1` 直接跑這支腳本。烘貼圖用 CPU 大約要二十分鐘；環境變數 `BAKE_SPP` 調取樣數（預設 24），`NOBAKE=1` 只產生 `.blend` 不烘也不匯出，`WEAPONS_ONLY=1` 只重新匯出 `build_bu_zu.py` 的武器和單獨的零件、兵種主檔不動。烘好的貼圖會存一份在 `tex_cache/`，只改了臉時可以用 `BAKE_ONLY=Head_A,Head_B,…` 只重烘那幾組；戰車只改了低面數替代品時用 `BAKE_ONLY=ChariotNear,ChariotFar`，不到一分鐘。

只有要改臉、手、靴等有機部位的造型時才需要重跑 `build_organic.py`，它另外需要 `scipy` 和 `scikit-image`。八種臉的差異寫在 `face_variants.py` 的 `FACES` 參數表，人像上的特徵點座標寫在 `build_organic.py` 的 `MARKS`；換一張人像或多加一張臉，就是加一組參數和特徵點：

```bash
python build_organic.py head hair arm hand boot bracer foot
```

## 已知限制

- 原檔的三角面數偏高（甲片每片都是實體），適合特寫；部隊上場請用 `lod/` 裡的版本。LOD 是自動減面的，LOD3 近看甲片邊緣會有缺角，只適合遠景。
- Unity 沒有內建 glTF 匯入，要裝 glTFast 套件，或從 `.blend` 另外匯出 FBX。`.gltf`、`.bin`、`textures/` 要維持相對位置。
- 貼圖是照 T-pose 烘的，縫隙陰影不會隨姿勢改變。
- 身甲的甲片是整片滑動、不會彎，腰彎到極限（深蹲、大幅扭腰）時相鄰兩排會稍微錯開或互相穿過一點。
- 馬甲的當胸、搭後只有下半截跟著腿擺，幅度是腿的一半；沒有布料模擬。馬耳造型簡單。
- 胡服騎射的袍襬是硬綁在大腿和前後襬骨頭上的四片，騎馬時分向兩側、後襬搭在馬臀上，不會真的垂墜。帽沿的毛皮是一圈實體加短毛束，LOD2 以下只剩那一圈。開弓時弓身不會彎、弦不會拉開（弓是靜態網格）。
- 齊國技擊背後的弓是硬的，綁在 `quiver` 骨上跟著上身動；整張弓都在肩寬之內，但大幅彎腰時下梢會離開臀部往後翹。
- 走和跑是原地循環，位移要由引擎給；上半身維持持械站姿。倒地是往前趴，所以背後的箭箙、弓、糧袋都朝上；腰前的帶扣、腰囊和前襬壓在身體下面，會稍微陷進地面。兵器落地的位置是照趴下後手的位置算的，地面不平時引擎要自己處理。這四個動作沒有針對騎姿或車上的乘員另外做。
- 楚國犀甲兵肩上的漆甲是硬綁在 `shoulder` 骨上的，手高舉時下面的披膊會頂到它。鹿角和長羽都是硬的。冑、披膊、長甲裙的造型和秦、魏的相同，只有顏色不同。
- 齊國技擊藍袍版的雉尾是硬的，往兩側各伸出約 0.46 公尺，比肩膀寬，密集隊形會穿到旁邊的人，不需要就關掉 `JijiLanTails`。袍襬和胡服騎射一樣是硬綁在大腿和前後襬骨頭上的四片。右肩沒有披膊，`Pauldron.R` 不在這個兵種裡。
- 韓國勁弩的強弩是把輕弩整把放大再加飾件，弩機的構造沒有另外做。腰鉤是掛著的裝飾，沒有上弦的動作。
- 燕國北騎和燕國戰馬照設定圖做了馬鐙；戰國時代還沒有馬鐙，介意的話把 `Stirrup.L/R` 關掉。毛皮是一圈實體加短毛束，LOD2 以下只剩那一圈。燕馬的體型和其他的馬相同（設定圖畫的是較矮壯的馬），只改了毛色和鬃。鞍囊和氈卷是硬綁在 `body` 骨上的，馬奔跑時臀部的皮會在它們下面滑動。
- 主將的披風沒有布料模擬：上半跟軀幹、下半跟 `flap_back`，大動作時會穿過手臂或劍鞘；因為披風會蓋住右後腰，主將沒有帶設定圖上的箭箙和弓。雉尾是硬的，往兩側各伸出約 0.46 公尺，密集隊形不需要就關掉 `JiangTails`。獸首、冑上的翼飾是簡化的造型，近看不如設定圖細。鞘上沒有畫朱紋。
- 主將騎兵的袖是暗紅的、襬是黑的，和主將相反；兩者的冑和披膊造型相同，只差冑飾。秦國銳士高辨識度版的甲、披膊、甲裙造型和原本的灰綠袍系列相同，辨識度來自全黑的配色、高立領、髮髻、交叉綁腿和長鈹。
- 戰車的 LOD2、LOD3 每條藤條各自減成幾節的扁條，編織的起伏比原檔平。要更省面數，把 `Box`、`Wheel`、`Axle`、`Pole` 換成 `parts/` 裡的低面數替代品。
- 四匹馬的鞍布底下沒有馬身（避免減面後馬身從布下面穿出來），布和馬身在邊緣重疊 4 公分以上。
- 揹著的弩是硬的，綁在 `chest` 骨上；離背 1–5 公分，照身體最大的動作留的。揮戟 `Strike_Ji` 扭腰太大，會碰到箭箙，弩兵沒有這個動作。
- 匯出檔用 Khronos 的 glTF Validator 檢查過，沒有錯誤；有兩類警告：沒有附切線（引擎會照法線貼圖自己算）、蒙皮網格不在場景根節點（Blender 匯出器的慣例）。
- 這個資料夾現在約 642 MB（含 `lod/`）。
- 臉部貼圖是正面投影，人像原本的光影也在裡面；側臉靠近耳朵的地方是手繪膚色接上去的，被頰甲遮住。
