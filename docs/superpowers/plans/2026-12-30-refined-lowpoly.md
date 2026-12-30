# 精緻低多邊形美化 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把士兵、馬、戰車和戰場換成精緻低多邊形造型，加上較豐富的動作、真的影子，並讓鏡頭能拉近到小隊距離。

**Architecture:** 沿用現有做法：`models.js` 在瀏覽器裡用程式拼出合併幾何體，每個頂點帶零件編號，`soldierMaterial()` 的頂點著色器依零件編號做動作；`game.js` 用 InstancedMesh 批次繪製。`sim.js` 不動。

**Tech Stack:** Three.js r128（CDN，全域 `THREE`）、傳統 `<script>`、無建置。開發驗證用 Node、`three@0.128.0`（npm，僅開發）與 Playwright。

**Spec:** `docs/superpowers/specs/2026-12-30-refined-lowpoly-design.md`

## Global Constraints

- `sim.js` 一個字都不改，仍可在 Node 裡 `require`。
- 維持 Three.js r128、純靜態網頁；不加模型檔、貼圖檔、建置步驟。玩遊戲不需要安裝任何東西。
- 不改戰鬥規則、數值、操作方式、既有介面文字。
- 三角形上限：步兵 700、騎兵含馬 1,300、戰車 4,000；馬陵全場低於 600,000。
- 鏡頭最近距離 6；距離 30 以內俯角放平到約 12 度；30 以外和現在一樣。
- 畫質兩檔：高、低。觸控裝置預設低。低檔不開陰影貼圖（用腳下圓斑）、草叢數量為四分之一。
- 不做臉部五官。
- 各兵種裝備與七國頭飾照 spec 第 1、2 節的兩張表。

## Review Focus

- 每一種「兵種 × 國 × 是否主將」組合都要能產生幾何體，不丟例外、不超預算（Task 2、5 的測試逐一跑）。
- 陣亡與潰逃：倒地的人四肢不再擺動，倒地後陰影不留在原地（Task 3 截圖檢查「接戰中」畫面）。
- 馬陵黃昏：主光很低，陰影很長，不能出現大片條紋或整片發黑（Task 7 截圖檢查馬陵）。
- 直式手機比例下拉到最近：名牌不擋人、近裁剪面不切到士兵（Task 4 以 390×844 截圖）。
- 戰鬥中切換畫質：戰況不能重置，選取的部隊仍在（Task 7 測試）。

---

## 檔案結構

| 檔案 | 責任 |
|---|---|
| `models.js` | 配色、人形產生器、兵器、馬、戰車、動作著色器、陰影用材質、旗子與火光貼圖 |
| `scenery.js`（新） | 戰場景物的幾何體：樹、石、草叢、天空球、遠山。只產生幾何體，不碰場景 |
| `game.js` | 場景、鏡頭、繪製、操作、介面；`buildEnv` 用 `scenery.js` 的幾何體 |
| `index.html` | 多載入 `scenery.js`；暫停選單多一顆畫質按鈕 |
| `tools/check-sim.js`（新） | Node：`require('../sim.js')`，跑一場自由會戰到分出勝負 |
| `tools/check-models.js`（新） | Node：載入 three@0.128 與 `models.js`、`scenery.js`，逐一產生幾何體並檢查預算 |
| `tools/shots.js`（新） | Playwright：開遊戲、截固定畫面、檢查沒有錯誤與三角形總數 |
| `tools/package.json`（新） | 開發用相依：`three@0.128.0` |

除錯掛鉤：網址帶 `?debug` 時 `game.js` 設 `window.__game = { C, R, get w() { return w; }, state: () => state }`，只給 `tools/shots.js` 用。

---

### Task 1: 開發驗證工具

**Files:**
- Create: `tools/package.json`, `tools/check-sim.js`, `tools/check-models.js`, `tools/shots.js`, `.gitignore`
- Modify: `game.js`（加 `?debug` 掛鉤）

**Interfaces:**
- Produces: `node tools/check-sim.js`（成功印 `sim ok`）；`node tools/check-models.js`（成功印每種模型三角形數與 `models ok`）；
  `node tools/shots.js [名稱...]` 把截圖寫到 `tools/out/<名稱>.png`，任何頁面錯誤或主控台錯誤都以非零結束。
  截圖名稱：`menu, setup-<國>, field, squad, close, melee, pass, river, maling, portrait`。
- `shots.js` 用 `page.route` 把 CDN 的 `three.min.js` 換成 `tools/node_modules/three/build/three.min.js`。

- [ ] **Step 1:** `tools/check-sim.js`：`createBattle(fieldScenario('wei','qin','plain'))`，最多跑 `20*60/DT` 步，斷言 `battleResult(w).winner !== null`。
- [ ] **Step 2:** 跑 `node tools/check-sim.js`，預期印 `sim ok`。
- [ ] **Step 3:** `tools/check-models.js`：用 `vm` 在帶 `THREE` 的環境載入 `models.js`；對 12 兵種 × 7 國 × 主將與否呼叫 `soldierGeo`，
  斷言三角形數 ≤ 預算、有 `aPart` 屬性、最低點 `y ≥ -0.02`。此時以現有模型跑，預期通過（現有模型很省）。
- [ ] **Step 4:** `tools/shots.js` 與 `?debug` 掛鉤；`melee` 是開戰後按「全軍出擊」、2 倍速等到 `w.log.kills` 兩邊都大於 0 再截。
- [ ] **Step 5:** 跑 `node tools/shots.js menu field`，預期產生兩張圖、無錯誤。
- [ ] **Step 6:** Commit。

### Task 2: 人形產生器與八種步兵、七國頭飾

**Files:** Modify `models.js`；Test `tools/check-models.js`

**Interfaces:**
- Produces（全域）：
  - `PART = { body:0, legL:1, legR:2, armThrust:3, hoofF:4, hoofB:5, wheel:6, armChop:7, armSweep:8, armShoot:9, armOff:10, shinL:11, shinR:12, neck:13 }`
  - `man(opts) → 零件清單`，`opts = { kind, pal, state, up=0, seated=false, lead=false }`；`kind` 為兵種代號。
  - `soldierGeo(type, state, lead) → THREE.BufferGeometry`（簽名不變，屬性 `position, normal, color, aPart`）
  - `MODEL_BUDGET = { foot: 700, horse: 1300, che: 4000 }`
- 關節高度（著色器要用，單位公尺，縮放前）：髖 0.90、膝 0.48、肩 1.42。正面朝 +x，持械手在 +z。

- [ ] **Step 1:** 在 `check-models.js` 加斷言：步兵（非騎、非車）三角形數 **≥ 250**（證明換過了）且 ≤ 700；每個步兵幾何體含零件 `shinL`、`shinR`、`armOff`。
- [ ] **Step 2:** 跑，預期 FAIL（現有模型沒有小腿零件）。
- [ ] **Step 3:** 重寫 `man()`：頭、頸、軀幹（上寬下窄、前後壓扁）、腰裙、左右上臂前臂與手、大腿、小腿、鞋；
  盔甲四種（無甲 `nu`；輕甲 `ji, jiji, ruishi, jinnu, qi, beidi`；重札甲 `wuzu, wunu, lead`；犀甲 `xijia`），以兩三段深淺色帶表示甲片；底面與內側用較深色。
- [ ] **Step 4:** 兵器與盾：戟、弩、大弩（帶腳踏環）、劍、雙手長劍、圓盾、雙弧長盾、大方盾、箭箙；持械手臂的零件編號依兵種：
  前刺 `ji, wuzu, wunu`；劈砍 `jiji, xijia`；橫掃 `ruishi`；射擊 `nu, jinnu`。
- [ ] **Step 5:** 七國頭飾 `headgear(state, kind)`，照 spec 第 2 節的表。
- [ ] **Step 6:** 跑 `node tools/check-models.js`，預期 PASS。
- [ ] **Step 7:** `node tools/shots.js setup-wei setup-qin setup-chu setup-qi setup-yan setup-zhao setup-han`，逐張看圖。
- [ ] **Step 8:** Commit。

### Task 3: 動作著色器

**Files:** Modify `models.js`（`soldierMaterial`）、`game.js`（`draw` 裡的 `aAnim`）

**Interfaces:**
- Consumes: Task 2 的 `PART` 與關節高度。
- Produces: `soldierMaterial()`；`soldierDepthMaterial()`（給 Task 7 的陰影用，套同一段頂點動作，`MeshDepthMaterial` 加 `depthPacking: RGBADepthPacking`）。
  兩者共用一個 `animChunk` 字串。`aAnim` 仍是 `vec3(步伐相位, 移動量 0–1, 出手進度 0–1)`。

- [ ] **Step 1:** 著色器：大腿繞髖擺、小腿跟著大腿再繞膝彎（只在往前擺時彎）、非持械手臂反向擺、身體起伏；
  持械手臂依零件編號做前刺、舉起劈下、橫掃、舉弩平端四種；待機呼吸；馬腿與頸部點頭。
- [ ] **Step 2:** `game.js`：待機時把時間與 `m.off` 併入相位，讓每人呼吸不同步；倒地的人移動量與出手進度歸零（現有行為保留）。
- [ ] **Step 3:** `node tools/shots.js field melee`，確認著色器編譯無錯誤（主控台無 `THREE.WebGLProgram` 錯誤），看圖確認姿勢與倒地。
- [ ] **Step 4:** Commit。

### Task 4: 鏡頭拉近

**Files:** Modify `game.js`

**Interfaces:**
- Produces: `pitch()` 改為 `mix(0.21, 原本算式, smooth(6, 30, C.d)) + C.tilt`，下限 0.12；`C.d` 下限 6（`setCam` 與滾輪兩處，觸控縮放若有另一處一併改）；
  相機近裁剪面 0.3；名牌高度在距離 30 以內從 7.4 內插到 3.2。

- [ ] **Step 1:** 在 `shots.js` 的 `close` 畫面加斷言：滾輪拉到底後 `__game.C.d === 6`。跑，預期 FAIL（目前是 18）。
- [ ] **Step 2:** 實作。
- [ ] **Step 3:** `node tools/shots.js squad close portrait`，預期 PASS；看圖確認接近平視、名牌不擋人、沒有被近裁剪面切掉。
- [ ] **Step 4:** Commit。

### Task 5: 騎兵、戰車、主將

**Files:** Modify `models.js`；Test `tools/check-models.js`

**Interfaces:**
- Consumes: `man(opts)`。
- Produces: `horse(pal, coat) → 零件清單`（頭頸用 `PART.neck`，前腿 `hoofF`、後腿 `hoofB`）；`chariot(pal, state) → BufferGeometry`；
  `soldierGeo` 對 `qi, beidi, qishe, che` 與 `lead` 回傳新模型。

- [ ] **Step 1:** `check-models.js` 加斷言：騎兵三角形數 ≥ 450 且 ≤ 1,300；戰車 ≥ 1,500 且 ≤ 4,000；主將幾何體的最高點比同兵種非主將高。跑，預期 FAIL。
- [ ] **Step 2:** 馬：頭、頸、軀幹、四條兩段腿、尾、鬃、鞍墊（國別色）。騎者用 `man({ seated: true })`；北騎毛皮、騎射持弓與箭箙。
- [ ] **Step 3:** 戰車：輻條輪圈、車廂、轅、衡、四馬、三人（御者、弩手、戟手）。
- [ ] **Step 4:** 主將：重札甲、冠、國別色披風、白馬，整體放大 1.12（沿用現有 `lead` 縮放）。
- [ ] **Step 5:** 跑 `check-models.js` 預期 PASS；`node tools/shots.js setup-yan setup-zhao setup-qin maling` 看圖。
- [ ] **Step 6:** Commit。

### Task 6: 戰場

**Files:** Create `scenery.js`；Modify `game.js`（`buildEnv`、`LOOK`）、`index.html`（載入 `scenery.js`）；Test `tools/check-models.js`

**Interfaces:**
- Produces（`scenery.js` 全域，沿用 `models.js` 的 `merge, box, cyl, ball`）：
  `pineGeo(v)` v=0..2、`leafGeo(v)` v=0..1、`rockGeo(v)` v=0..2、`grassGeo()`、`flowerGeo()`、
  `skyGeo(top, horizon)`（帶頂點色的球）、`hillsGeo(color, seed)`（地平線一圈遠山）。
- `game.js` 的 `buildEnv(id)`：戰場範圍 `bounds` 內網格 1.5 公尺、外圍 3 公尺；逐頂點上色；道路車轍；
  草叢數量 `GRASS = 9000`（Task 7 會乘畫質係數）；渡河圖水面逐頂點起伏並在淺灘加白沫。`LOOK` 每張圖加 `top`（天頂色）。

- [ ] **Step 1:** `check-models.js` 加：各景物幾何體可產生、有 `color` 屬性；`pineGeo(0..2)` 三者頂點數不全相同。跑，預期 FAIL。
- [ ] **Step 2:** 寫 `scenery.js`。
- [ ] **Step 3:** 改 `buildEnv`：地面、細節、樹石、天空、遠山、水。馬陵的白樹、刻字、火光、原有光色保留。
- [ ] **Step 4:** 跑 `check-models.js` 預期 PASS；`node tools/shots.js field pass river maling close`，看圖；斷言 `R.info.render.triangles < 600000`（馬陵）。
- [ ] **Step 5:** Commit。

### Task 7: 影子與畫質檔位

**Files:** Modify `game.js`, `index.html`

**Interfaces:**
- Consumes: `soldierDepthMaterial()`（Task 3）。
- Produces: `let quality = 'high' | 'low'`；`setQuality(q)` 即時套用且**不重建戰況**（只切換 `R.shadowMap.enabled`、主光 `castShadow`、圓斑顯示、草叢 `count`）；
  暫停選單按鈕 `#qual`，文字「畫質：高」／「畫質：低」；選擇併入現有 `save()` 的快照，並寫 `localStorage['zhanguo.quality']`。
  預設：`matchMedia('(pointer:coarse)').matches ? 'low' : 'high'`。
- 陰影：2048 貼圖，正交範圍為鏡頭注視點周圍 `clamp(C.d * 1.2, 30, 120)`，每幀跟著注視點移動並對齊貼圖格以免抖動。

- [ ] **Step 1:** `shots.js` 加測試 `quality`：開戰、選第 1 隊、暫停、按 `#qual`；斷言按前後 `__game.w` 是同一個物件、`w.t` 沒有歸零、第 1 張卡仍是選取狀態、
  `R.shadowMap.enabled` 由 true 變 false。跑，預期 FAIL（沒有 `#qual`）。
- [ ] **Step 2:** 實作陰影：士兵 InstancedMesh 設 `castShadow` 與 `customDepthMaterial`；樹、石、旗投影；地面 `receiveShadow`。
- [ ] **Step 3:** 實作畫質切換與儲存。
- [ ] **Step 4:** `node tools/shots.js quality field squad close melee maling`，預期 PASS；看馬陵圖確認沒有條紋與整片發黑。
- [ ] **Step 5:** Commit。

### Task 8: 收尾

**Files:** Modify `README.md`

- [ ] **Step 1:** 跑 `node tools/check-sim.js && node tools/check-models.js && node tools/shots.js`（全部畫面），全數通過。
- [ ] **Step 2:** `git diff main -- sim.js` 必須為空。
- [ ] **Step 3:** 更新 README：檔案表加 `scenery.js` 與 `tools/`；待辦第 1 項標為完成；新增「手機幀率與低畫質檔位尚未在真機測過」。
- [ ] **Step 4:** Commit、push。
