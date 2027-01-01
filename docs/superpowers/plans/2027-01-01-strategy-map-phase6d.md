# 戰略大地圖第六階段之四：畫面做到寫實 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 大地圖的畫面以《Total War：三國》的寫實程度為目標重做：山有山谷和稜線、平原是一塊塊的田和小村子、河面映著天、樹一棵一棵、四季看得出來；拉到最遠看得見天下，拉到最近看得見路邊的草屋，中間不跳、不閃、不露縫。

**做法：** 山不再是疊起來的雜訊，改成「地面往上抬、河往下切」算出來，結果照樣存成 `realm.bytes`。地面和樹的頂點不放在網格裡，由顯示卡照編號自己算：地面分 260 塊、三級粗細，樹一棵十六個位元組、越遠越疏。田、路、小村子、國界細線各自一層。規則完全不動，規則裡走得過去的地方在畫面上也要看得出走得過去。

**技術：** C# 9、NUnit（net8.0）、Unity 6000.7 內建算繪管線、HLSL。

**規格：** `docs/strategy-map/plan.md` 第 6 節「6d 畫面」；使用者的話：「你可以參考 三國 TOTALWAR 的戰略大地圖」「做到它那種寫實程度。」「地圖要有做成 山脈 樹林 隘口 等地形」。原本排在 6c 之後，因為使用者特別在意，提前到 6a 之後先做。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。Game 用不到 Core、Art 的 internal。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則（`Terrain`、`Marching`、`World`）一行都不改；畫面要跟著規則：山是山、河是河、路走得通。
- 城、關、資源地、軍隊的正式模型由做模型的 session 做，這裡只調暫用模型的顏色和屋頂。
- 地形檔不超過 10 MB；能在開遊戲時算出來的貼圖就不放進專案。
- 進大地圖不能比現在慢太多（發佈檢查的機器上是 10 秒），畫面一卡一卡的工作都放到背景，一幀只交一點給顯示卡。
- 畫質「低」也要管大地圖。

### 數值

| 項目 | 數值 |
|---|---|
| 地形 | 1841 × 1561 點，一公里一點；高度 −4 到 30，山拉高約十倍 |
| 隆起和下切 | 由粗到細 8、4、2、1 公里，各 30、24、14、8 輪；每換一次格子把座標扭一扭，溝才不會橫平豎直；水的切割、坡太陡會塌、泥土慢慢滑 |
| 地面一塊 | 92 × 120 格；200 公里內每公里一點，600 公里內兩公里，再遠四公里（大約一格五個像素以上，明暗另外照坡向貼圖算）；四周一圈裙邊蓋住縫 |
| 樹 | 一棵 16 個位元組；130 公里外開始變疏，330 公里剩三成六，480 開始縮小，600 不見；零星的先收 |
| 樹影 | 240 公里內，畫質低不畫；背著太陽的坡只淡淡一層 |
| 小村子 | 全圖七百多個，5–10 間草屋；只在平的農田上，離城、資源地、路遠一點，西北的草原沒有；300 公里內才畫 |
| 畫質低 | 上面樹和村子的距離、地面變粗的距離都乘 .55；大地圖的「選單」裡也能切換 |
| 國界 | 一條細線，兩邊各自的國色往裡淡掉；河歸最近的岸，海岸不畫 |

## Review Focus

測試沒蓋到、最可能咬到人的五種情形：

1. **顯示卡不能在頂點階段讀結構化緩衝區**（很舊的內顯）：樹畫不出來可以，不能當掉或整個畫面壞掉。
2. **很寬、很高的視窗**（21:9、直的）：畫面角落的地面和樹不能缺一塊；`RealmRig.Sight` 看得到多遠要算對。
3. **飛過整張圖、反覆進出戰場、讀檔、換一局**：顯示卡上的東西不能一直變多，樹和村子不能留在舊的位置。
4. **鏡頭連續拉遠拉近**：地面換粗細、樹變疏時不能跳、不能露縫；樹的先後在 C#（`RealmWoods.Order`、`Keep`）和著色器（`RealmTree.cginc` 的 `Grow`）各算一次，兩邊要一致。
5. **城換主人以後的國界**：在背景重畫，河中間、海岸邊、荒野旁邊的線都要對。

---

### Task 1：地形改用隆起和下切

**Files:** Create `tools/campaign/Uplift.cs`；Modify `tools/campaign/Relief.cs`、`Assets/Scripts/Art/RealmLand.cs`、`Assets/Resources/Art/realm.bytes`；Test `Tests/Core.Tests/RealmLandTests.cs`

**Interfaces:** Produces `Uplift(int w, int h, double step, float[] high, float[] rise, float[] steep, float[] soft, float[] weak, bool[] still)`、`void Age(int rounds, double dt)`、`float[] High`、`float[] Flow`；`RealmLand.Roads : List<(float X, float Z)[]>`（每條路一公里一點，寫在地形檔最後）；`RealmLand.Damp`（多濕）。

- [x] 測試：規則裡的山要高、平原要平、河和海在水面下、路上不能太陡、城和資源地不泡水也不在陡坡上、每條路從城走到城不斷。
- [x] 抬升量照 `Atlas.Ridges`、`Atlas.Hills`、黃土高原；路和城附近抬得慢，水自己切出隘口。
- [x] `Level` 把二十一處資源地墊平；海岸多加三層小的雜訊，海底離岸就變深。
- [x] 樹林邊緣扭開、裡面有疏有密；山上北方只長在背陽的坡和溝裡。

### Task 2：田、路、起伏的貼圖

**Files:** Modify `Assets/Scripts/Art/RealmNoise.cs`；Test `Tests/Core.Tests/RealmNoiseTests.cs`

**Interfaces:** Produces `RealmNoise.Fields() : byte[]`（1024 見方 RGBA：另一種作物、剛翻的土、明暗、每塊地的亂數），接起來沒有縫。

- [x] 測試：左右上下接得起來；門檻從高到低，田一塊一塊均勻地開出來。

### Task 3：地面、樹、路由顯示卡算頂點

**Files:** Create `Assets/Scripts/Art/RealmMesh.cs`（`RealmMesh`、`RealmWoods`、`RealmRoads`）、`Assets/Shaders/RealmTree.cginc`、`RealmTreeShade.shader`、`RealmRoad.shader`；Modify `RealmView.cs`、`RealmRig.cs`、`RealmLand.shader`、`RealmTree.shader`、`ProjectSetup.cs`；Test `RealmMeshTests.cs`、`RealmRigTests.cs`

**Interfaces:** `RealmMesh.Weave(int every) : ushort[]`、`Level(double far) : int`；`RealmWoods.Plant(land, x0, z0, size) : Tree[]`（照先後排好）、`Upto(trees, far) : int`、`Order(seed)`、`Keep(far)`、`Light`；`RealmRoads.Strips(roads, out int[] from) : Edge[]`；`RealmRig.Sight(fov, aspect) : double`；`RealmView.Frame(World, RealmRig, Vector3 eye, float fov, float aspect, bool high, float dt)`。

- [x] 測試：地圖切得剛好、每一級蓋滿而且朝上、裙邊朝外、編號放得進兩個位元組、樹照遠近變疏而且零星的先收、路一路連到城、看得到多遠。
- [x] 顯示卡不能在頂點階段讀結構化緩衝區時不種樹，地面上照樣畫得出樹冠。

### Task 4：著色器：四季陽光、雲影、河面、雲海、國界細線

**Files:** Modify `Realm.cginc`、`RealmLand.shader`、`RealmWater.shader`、`RealmThing.shader`、`RealmLand.cs`（`RealmBorder.Paint`、`Banks`）；Test `RealmLandTests.cs`

- [x] 測試：國界兩邊的距離接起來剛好是零，旁邊是荒野也一樣。
- [x] 江南春天的水田、地圖邊緣的雲海、河面的倒影；拉遠了河帶一點藍才認得出來。

### Task 5：鄉間的小村子

**Files:** Create `Assets/Scripts/Art/RealmHamlets.cs`；Modify `RealmProps.cs`（人字頂、四面坡頂）；Test `RealmHamletTests.cs`

**Interfaces:** `RealmLand.Hamlets : List<(double X, double Z)>`、`RealmHamlets.Spots(land)`、`Houses(seed) : MeshData`、`Build(land, x0, z0, size) : MeshData`。

- [x] 測試：乾、平、在農田裡、不擠到城和路、每次開都一樣；每一點跟著地面。

### Task 6：試打包、量速度、文件

- [x] 本機預覽工具整理成 `tools/look`，改著色器不用每次等打包。
- [x] 試打包看截圖，照看到的修：陡坡上的樹影像灰石板、秋天的田像草蓆、大地圖上調不到畫質；放大看又找到兩件：溝橫平豎直像街道、遠看小河斷成一截一截。
- [x] 省一點顯示卡：遠處地面早一點變粗、樹比地面先畫；每幀時間和進大地圖的秒數記進 `docs/strategy-map/plan.md`。
- [x] 全套測試；`README.md`、`docs/strategy-map/plan.md` 更新。
