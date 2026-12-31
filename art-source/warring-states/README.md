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

**魏武卒**

![魏武卒三視圖](previews/wei_wuzu_three_view.jpg)
![三種臉](previews/faces.jpg)
![動作](previews/wei_wuzu_actions.jpg)
![特寫](previews/wei_wuzu_closeup.jpg)

**戟兵**（三視圖、揮戟、蹲下；右邊兩張換了 `Head_B`、`Head_C`）

![戟兵](previews/ji_bing.jpg)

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

**走、跑、受擊、倒地**（所有人物共用；上排 `Walk`、`Run`、`Hit`、`Death` 第 14 格，下排 `Death` 第 20、26、40 格：跪下、往前趴倒、兵器脫手落地）

![走跑受擊倒地](previews/actions_move.jpg)

**獨立的箭與弩矢**（上：箭 0.80 公尺；下：弩矢 0.42 公尺）

![箭與弩矢](previews/projectiles.jpg)

**低面數版本**（長戟步兵，原檔與 LOD1–3）

![LOD](previews/lod.jpg)

戰車（原檔與 LOD1–3）

![戰車 LOD](previews/chariot_lod.jpg)

## 檔案

模型是 `.gltf`（場景、骨架、動作的描述）＋ `.bin`（網格與動作資料）＋ `textures/` 裡的 JPEG 三種檔案一組，搬動時要一起搬、相對位置不變。貼圖全部集中在 `textures/`，同一張圖只存一份：灰綠袍系列十個兵種共用同一套、三張臉和劍全部人物共用、三種馬共用馬身那張。同系列的主檔也共用 `.bin`（`bu_zu.bin` 給灰綠袍系列十個兵種，`ji_che.bin` 給戟兵和車兵），重複的網格只存一份。

| 檔案 | 內容 |
|---|---|
| `textures/` | 所有模型共用的貼圖，檔名是 `<材質名>_color.jpg`、`_orm.jpg`、`_normal.jpg`（見下面「貼圖」） |
| `lod/` | 低面數版本：`<名稱>_lod1.gltf`、`_lod2`、`_lod3`，骨架、動作、材質、貼圖都和原檔相同，可以直接替換（見下面「低面數版本」） |
| `wei_wuzu.gltf`（＋`wei_wuzu.bin`） | 魏武卒主檔：身體、盔甲、兜鍪、隨身裝備，加上預設的臉 `Head_A`；含骨架、蒙皮、全部動作和貼圖。**不含武器** |
| `ji_bing.gltf`（＋`ji_che.bin`） | 戟兵主檔：皮甲、皮冑、長袖袍、綁腿、劍鞘、乾糧袋，加上 `Head_A`；骨架和動作同上。**不含武器** |
| `heads/head_a.gltf`、`head_b.gltf`、`head_c.gltf` | 三種臉，各自一個蒙皮網格（皮膚＋鬚眉＋眼）和自己的貼圖；所有人物共用 |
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
| `weapons/arrow.gltf`、`weapons/bolt.gltf` | 射出去用的箭（全長 0.80 公尺）和弩矢（0.42 公尺）。原點在桿的正中央，檔案的 +Y 是飛行方向（鏃尖在 y = +0.40 / +0.21，尾端在 y = −0.40 / −0.21）；452 / 400 個三角面，兩者共用一張 512 的貼圖 |
| `wei_wuzu.blend`、`ji_bing.blend` | Blender 5.3 檔，含程序化材質（Cycles）和 UV；三張臉和武器都在裡面，`Head_B`、`Head_C` 預設隱藏 |
| `horse.gltf`、`horse.blend` | 戰馬：棗騮馬身、鬃尾、轡頭、鞍墊與挽具；25 根骨頭，動作 `Idle`、`Walk`（32 格循環）、`Gallop`（16 格循環）。`Reins` 是由銜拉到車衡的轡繩，單獨使用時可以關掉 |
| `horse_sdf.py`、`build_horse_organic.py`、`build_horse.py` | 馬身的隱式曲面（照設定圖側面輪廓放樣）→ 取網格存成 `organic/horse.npz` → 骨架、蒙皮、鬃尾、鞍轡、步態、烘貼圖 |
| `preview_horse.py` | 不經 Blender 直接把馬身算成素色圖，並疊上設定圖輪廓比對 |
| `horse_armored.gltf`、`horse_armored.blend` | 披甲戰馬：和 `horse.gltf` 同一匹馬身、同一張馬身貼圖，換成面簾、頸甲、當胸、搭後、鞍與鞍韉、肚帶、韁繩、束尾；27 根骨頭（多了 `saddle`、`rein`），動作同 `horse.gltf`。不含鬃毛（被頸甲蓋住） |
| `horse_riding.gltf`、`horse_riding.blend` | 趙國戰馬（胡服騎射的坐騎）：同一匹馬身和馬身貼圖，不披甲、留著鬃毛；鞍與鞍韉、肚帶、綴銅泡的攀胸、胸下的帶、頸帶、鞧帶與尻帶、垂飾、韁繩、尾巴偏下處紮三圈。骨頭和動作同披甲戰馬（27 根，含 `saddle`、`rein`） |
| `horse_barding.py` | 兩種騎乘馬的鞍具，以及披甲戰馬的馬甲；由 `build_horse.py` 在 `UNIT=armored`、`UNIT=riding` 時載入 |
| `chariot.gltf`、`chariot.blend`、`build_chariot.py` | 戰車車體：車輿、軸、兩輪、輈與衡軛、轡繩；10 根骨頭，動作 `Rest`、`Roll`（輪子轉一圈，48 格循環，車輿微微顛動） |
| `che_bing.gltf`（＋`ji_che.bin`）、`che_bing.blend` | 車兵主檔：和戟兵同款的皮甲、皮冑，袍是米色；動作多了 `Drive`（御者執轡）、`Hold_Bow`、`Aim_Bow`。**不含武器、髮髻、箭箙** |
| `parts/hair_topknot.gltf`、`quiver.gltf`、`quiver_strap.gltf` | 車左弓手用的零件：束髮髮髻（取代皮冑）、背上的箭箙、箭箙背帶 |
| `nu_bing.gltf`、`gong_bing.gltf`、`chang_ji.gltf`、`dun_bing.gltf`、`qin_ruishi.gltf`、`zhong_qibing.gltf`、`zhao_qishe.gltf`、`qi_jiji.gltf`、`chu_xijia.gltf`、`qi_jiji_lan.gltf` | 灰綠袍系列十個兵種的主檔（共用 `bu_zu.bin`），各含身體、甲、該兵種的零件和 `Head_A`。**不含武器** |
| `bu_zu.blend`、`bu_zu_units.json` | 灰綠袍系列的總檔：十個兵種的全部零件和武器（含箭與弩矢）都在裡面，預設顯示長戟步兵，袍是灰綠的（齊、楚的換色材質 `qi_*`、`chu_*` 也在檔案裡，`UNIT=qi_jiji NOBAKE=1` 或 `UNIT=chu_xijia NOBAKE=1` 重建就會直接套上）；`bu_zu_units.json` 列出每個兵種用哪些物件 |
| `assemble_chariot.py`、`assemble_cavalry.py` | 把戰車＋馬＋乘員、騎兵＋披甲戰馬組在一起的示範（也是預覽圖的來源） |
| `make_lod.py` | 從匯出的 `.gltf` 產生 `lod/` 裡的三級低面數版本 |
| `pack_shared.py` | 把同系列主檔的 `.bin` 合併成共用的一個（不需要 Blender） |
| `soldier_core.py` | 共用核心：骨架、姿勢與動作、幾何工具、甲片、衣領、手、頭、劍、材質、展 UV、烘貼圖、匯出 |
| `build_wei_wuzu.py`、`build_ji_bing.py`、`build_bu_zu.py` | 各兵種自己的造型，建完後呼叫核心烘貼圖並輸出上面的檔。`build_ji_bing.py` 加 `UNIT=che` 就是車兵；`build_bu_zu.py` 一次建出灰綠袍系列十個兵種（趙國胡服騎射的零件寫在 `zhao_parts.py`，齊國技擊的在 `qi_parts.py`，楚國犀甲兵的在 `chu_parts.py`，齊國技擊藍袍版的在 `qi_lan_parts.py`，箭與弩矢在 `projectiles.py`） |
| `build_organic.py` | 用隱式曲面雕出三種頭型、手臂、握拳的手、靴、護臂、穿草鞋的腳，並把人像對位成臉部貼圖，存成 `organic/*.npz` 和 `organic/face_*.png` |
| `faces_src/faces.png` | 三張臉的人像來源圖 |
| `refs/` | 各兵種的設定圖 |
| `dims.py` | 共用的人體尺寸（肩、肘、腕、髖、膝、踝、頭、握點） |
| `sdf_tools.py` | 隱式曲面工具（基本形狀、平滑聯集、雜訊、marching cubes） |
| `preview_organic.py` | 單獨預覽 `organic/*.npz` |
| `render_views.py` | 算三視圖和姿勢預覽圖（`BLEND=ji_bing.blend` 或 `GLB=ji_bing.gltf` 指定檔案，`lod/` 裡的檔也可以） |

## 組件怎麼用

**臉**：三種臉都綁在同一副骨架上（骨頭名稱和主檔完全相同），頭和頸是蒙皮，轉頭時頸部不會裂開。臉的貼圖來自 `faces_src/faces.png` 的三張人像：用眼角、眉、鼻翼、嘴角、下巴等特徵點把人像對到頭模的正面，頭型也照各張人像調過。

| 組件 | 樣子 |
|---|---|
| `Head_A` | 年輕、鵝蛋臉、厚唇（人像左） |
| `Head_B` | 清瘦、顴骨高、短鬍渣，左頰一道疤（人像中） |
| `Head_C` | 方臉、闊嘴、較滄桑（人像右） |

眉毛和鬍渣都在貼圖上，沒有另外的立體鬚眉；眼球是立體的。

換臉的做法是把主檔裡的 `Head_A` 網格拿掉（或隱藏），再把 `heads/head_b.gltf` 的網格綁到主檔的骨架上。在 Unity 裡就是把那張臉的 `SkinnedMeshRenderer` 的 `bones` 依名稱對到主檔的骨頭、`rootBone` 指到 `hips`。兜鍪是另一個物件（`Helmet`，掛在 `head` 骨頭上），三張臉共用。三張臉也可以直接裝到戟兵身上，做法相同。

**武器**：每把武器是一個不帶骨架的獨立網格，各有自己的貼圖。放到對應骨頭底下、位移和旋轉歸零就會對位：

| 武器 | 掛在 | 說明 |
|---|---|---|
| 戈 | `prop.L` | 魏武卒 `Stand_Ready`、`Strike_Ge` 的左手握法就是配這把 |
| 戟 | `prop.R` | 戟兵 `Stand_Ready`（右手拄戟）、`Strike_Ji` 配這把 |
| 弩 | `prop.R` | 魏武卒 `Stand_Ready` 的右手提弩 |
| 鞘中劍 | `scabbard` | 劍鞘本身留在主檔裡 |
| 拔出的劍 | `prop.L` 或 `prop.R` | 握把中心在原點 |

| 弓 | `prop.L` | 弓兵 `Stand_Ready`、`Aim_Bow`，車兵 `Hold_Bow`、`Aim_Bow`，胡服騎射 `Stand_Ready`、`Aim_Bow`、`Ride`、`Ride_Aim_Bow` |
| 輕弩 | `prop.R` | 弩兵 `Stand_Ready`（右手提弩）、`Aim_Crossbow` |
| 長戟、長柄戈、矛、十字戟、鉞戟、短戟 | `prop.R` | 長戟步兵、盾兵、重騎兵、齊國技擊（兩版）、楚國犀甲兵的 `Stand_Ready`（右手拄地）和各自的揮擊動作；矛也配 `Ride`、`Ride_Thrust` |
| 長銅劍 | `prop.R` | 秦銳士 `Stand_Ready`（劍尖朝下）、`Slash` |
| 大盾 | `prop.L` | 盾兵的左手；盾兵的動作都帶著持盾的左臂 |

`prop.L` / `prop.R` 是手掌裡的握點骨頭，換別的武器也是掛在這兩根上。

**灰綠袍系列的零件**：十個兵種是同一副身體（灰綠麻袍、紅繩編綴的暗紅漆皮甲、腰帶、寬褲、劍鞘）加上不同的零件；趙國胡服騎射連身甲也換掉（整片皮甲取代編綴甲）；齊國技擊（兩版）、楚國犀甲兵的身體和甲沿用同一份網格，只換顏色（見表格下面）。零件都是主檔裡的獨立物件，要混搭就從 `bu_zu.blend` 或別的主檔拿：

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

**換色版**：齊國技擊、楚國犀甲兵的身體和甲與長戟步兵是同一份網格、同一組 UV，只是材質換掉。齊國換成 `QiBody`、`QiArmor`：底色貼圖另烘一張（絳紅的袍、藍灰的領與下襬、玄色的褲），粗糙度和法線直接用 `BzBody`、`BzArmor` 那兩張。楚國換成 `ChuBody`、`ChuArmor`、`ChuHeavy`、`ChuQin`（黑漆甲片、鎏金包邊、朱紅的袍、玄色的褲，胸背有朱漆雲紋）：漆面比皮甲亮、包邊是金屬，所以底色和粗糙度／金屬兩張都重烘，只有法線沿用。齊國藍袍版換成 `LanBody`、`LanArmor`（靛藍的袍、絳紅的領與下襬、藏青的褲，只重烘底色）；它的右袖和右肩是絳紅的，所以所有兵種的右袖、右肩現在都用獨立的材質 `robe_alt`（其他兵種和 `robe` 同色，看不出差別）。換色用的材質（`qi_*`、`chu_*`、`lan_*`）都標成保留，會存在 `bu_zu.blend` 裡。要再做別國的配色，在 `build_bu_zu.py` 的 `core.PALETTES` 加一組材質對照就好（`kinds=('color', 'orm')` 表示連粗糙度一起重烘）。

**戰車**：`chariot.gltf` 的骨架上有五根用來對位的骨頭。把人物骨架的原點放到 `seat.L`（車左弓手）、`seat.C`（御者）、`seat.R`（車右戟兵）上，把 `horse.gltf` 的原點放到 `hitch.L`、`hitch.R` 上就會對齊：軛剛好架在馬的頸根，轡繩末端剛好在御者 `Drive` 姿勢的兩手。三名乘員都用 `che_bing.gltf`：車右戴冑、掛戟（`Stand_Ready`）；御者戴冑、不拿武器（`Drive`）；車左把 `Helmet` 換成 `parts/hair_topknot.gltf`，加上 `parts/quiver.gltf`、`quiver_strap.gltf`，左手掛弓（`Hold_Bow`）。`wheel.L`、`wheel.R` 繞車軸轉，`body` 可以做顛簸。

**騎兵**：`zhong_qibing.gltf` 的 `Ride`、`Ride_Thrust` 是騎姿，這兩個動作裡骨架原點就是鞍上的坐點。把騎兵骨架掛到 `horse_armored.gltf` 的 `saddle` 骨頭底下（位移和旋轉歸零）就會坐在鞍上並跟著馬身起伏；再把馬的 `rein` 骨頭（韁繩末端，平常搭在鞍前）移到騎兵的 `prop.L`，韁繩就會接到他的左手。右手是矛（`prop.R`）。

`zhao_qishe.gltf` 配 `horse_riding.gltf` 的做法相同，只是他左手拿弓：`Ride` 時把 `rein` 移到 `prop.R`（右手執韁）；`Ride_Aim_Bow` 是放開韁繩開弓，`rein` 留在原位不動，韁繩就搭在鞍前。兩種騎兵和兩種騎乘馬的 `saddle`、`rein` 位置一樣，可以互換。

## 結構

- 座標：Z 向上，角色面向 -Y，單位公尺。Rest pose 是 T-pose。身高約 1.73 m（不含盔）。匯出的 glTF 依慣例是 Y 向上（武器例外，見上）。
- 人物 36 根骨頭。原檔的三角面數（含一張臉）：魏武卒約 24 萬，戟兵、車兵約 20 萬，灰綠袍系列 21–24 萬；臉每張約 6.1 萬，戈 2,520、弩 2,172、劍 1,480、大盾 14,744、其餘兵器約 1,000–2,600。戰車 3.5 萬。低面數版本見下面。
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
| `Strike_Ge`（魏武卒、盾兵）/ `Strike_Ji`（戟兵、車兵、長戟步兵、齊國技擊兩版、楚國犀甲兵）/ `Strike_Spear`（重騎兵）/ `Slash`（秦銳士） | 單手揮擊，示範用 | 1–32 |
| `Aim_Crossbow`（弩兵） | 提弩 → 端平瞄準 | 1–30 |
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
| `Head_A` / `Head_B` / `Head_C` | 2048 | 各一張臉（所有人物共用） |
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
| `BzJiCross` / `BzJiYue` / `BzJiDuan` / `BzArrow` | 1024 / 1024 / 1024 / 512 | 十字戟；鉞戟；短戟；箭與弩矢 |
| `BzPole`、`BzShield`、`BzCrossbow` | 2048 / 2048 / 1024 | 長戟、長柄戈、矛、長劍共用一張；大盾；輕弩 |
| `ChariotBox` / `ChariotRun` | 4096 / 2048 | 車輿；軸、輪、輈、衡軛、轡繩 |
| `Horse` | 4096 | 馬身、鬃、尾（三種馬共用） |
| `HorseTack` | 2048 | 戰馬的挽具與轡頭 |
| `HorseArmor` / `HorseSaddle` | 4096 / 2048 | 披甲戰馬：面簾、頸甲、當胸、搭後；鞍、鞍韉、轡頭、韁繩、束尾 |
| `HorseRide` | 2048 | 趙國戰馬：鞍、鞍韉、轡頭、攀胸、鞧帶、銅泡、韁繩、束尾 |

`.blend` 保留原本的程序化材質（磨損、銅鏽、麻布織紋、漆面、縫隙陰影，臉則是人像貼圖），要改質感就改那裡再重烘。

## 低面數版本

`lod/` 裡每個人物、馬和戰車各有三級，另外三張臉、髮髻、大盾也有（給換臉、換零件用）。骨架、骨頭名稱、動作、材質和貼圖都和原檔相同，引擎裡依距離切換網格即可。

| | 原檔 | LOD1（中距離） | LOD2（遠） | LOD3（大部隊遠景） |
|---|--:|--:|--:|--:|
| 魏武卒 | 240,563 | 55,411 | 14,512 | 5,032 |
| 戟兵、車兵 | 197,405 | 32,608 | 11,071 | 4,320 |
| 弩兵、弓兵 | 244,118 | 49,364 | 14,591 | 5,211 |
| 長戟步兵、盾兵 | 225,837 | 47,858 | 14,171 | 5,080 |
| 秦國銳士 | 243,667 | 54,855 | 17,143 | 6,009 |
| 重騎兵 | 215,309 | 45,398 | 14,043 | 5,012 |
| 趙國胡服騎射 | 237,577 | 46,923 | 10,207 | 4,023 |
| 齊國技擊 | 233,029 | 49,354 | 15,396 | 5,674 |
| 楚國犀甲兵 | 257,433 | 56,479 | 17,679 | 6,609 |
| 齊國技擊（藍袍版） | 277,344 | 51,465 | 15,814 | 6,235 |
| 戰馬 | 107,264 | 20,213 | 9,197 | 1,739 |
| 披甲戰馬 | 181,024 | 57,241 | 14,963 | 3,893 |
| 趙國戰馬 | 124,244 | 22,305 | 10,059 | 1,856 |
| 戰車 | 35,498 | 10,609 | 6,456 | 3,856 |
| 臉（每張） | 60,951 | 10,359 | 2,741 | 731 |

數字是三角面數，人物含一張臉、不含武器。做法是把釘、繩結等小零件依大小拿掉，其餘用 Decimate 減面；每片甲片至少保留一個薄盒子，LOD3 只留正反兩面。甲片的縫隙、釘、編繩的細節原本就烘在法線和底色貼圖裡，所以遠看差別不大。武器本來就只有一兩千面，沒有另外做。

## 重新產生

```bash
blender -b -P build_wei_wuzu.py
blender -b -P build_ji_bing.py      # 臉和劍的貼圖直接用 tex_cache/ 裡魏武卒烘好的, 所以要先跑過上面那支
UNIT=che blender -b -P build_ji_bing.py      # 車兵 (連同弓、髮髻、箭箙)
blender -b -P build_bu_zu.py        # 灰綠袍系列十個兵種和它們的武器、箭與弩矢; 弓的貼圖用車兵烘好的
blender -b -P build_horse.py
UNIT=armored blender -b -P build_horse.py    # 披甲戰馬; 馬身貼圖用上面那支烘好的
UNIT=riding blender -b -P build_horse.py     # 趙國戰馬; 馬身貼圖同上
blender -b -P build_chariot.py
blender -b -P make_lod.py           # lod/ 裡的三級低面數版本 (讀上面匯出的 .gltf)
python pack_shared.py               # 同系列的主檔合併成共用的 .bin; 要在 make_lod.py 之後跑
blender -b -P assemble_chariot.py   # 組合示範 -> chariot_team.blend (不進版控)
blender -b -P assemble_cavalry.py   # 組合示範 -> cavalry_team.blend (不進版控)
TEAM=zhao blender -b -P assemble_cavalry.py  # 胡服騎射上馬 -> zhao_team.blend (不進版控)
```

沒有安裝 Blender 時，也可以用 Python 3.13 加 `pip install bpy==5.3.1` 直接跑這支腳本。烘貼圖用 CPU 大約要二十分鐘；環境變數 `BAKE_SPP` 調取樣數（預設 24），`NOBAKE=1` 只產生 `.blend` 不烘也不匯出。烘好的貼圖會存一份在 `tex_cache/`，只改了臉時可以用 `BAKE_ONLY=Head_A,Head_B,Head_C` 只重烘那幾組。

只有要改臉、手、靴等有機部位的造型時才需要重跑 `build_organic.py`，它另外需要 `scipy` 和 `scikit-image`。三種頭型的差異寫在檔案開頭的 `FACES` 參數表，人像上的特徵點座標寫在 `MARKS`；換一張人像或多加一張臉，就是加一組參數和特徵點：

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
- 戰車的 LOD2、LOD3 每條藤條各自減成幾節的扁條，側板仍是密的，但編織的起伏比原檔平。
- 匯出檔用 Khronos 的 glTF Validator 檢查過，沒有錯誤；有兩類警告：沒有附切線（引擎會照法線貼圖自己算）、蒙皮網格不在場景根節點（Blender 匯出器的慣例）。
- 這個資料夾現在約 327 MB（含 `lod/`）。
- 臉部貼圖是正面投影，人像原本的光影也在裡面；側臉靠近耳朵的地方是手繪膚色接上去的，被頰甲遮住。
