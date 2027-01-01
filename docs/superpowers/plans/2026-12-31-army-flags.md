# 軍旗重新設計施工計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 戰場和大地圖的軍旗換成甲案：方形旗身、長飄帶、毛筆字、兵種旗徽、髹漆旗杆。

**Architecture:** 形狀、配色、風、兵種對旗徽都在 `Art`，不碰 Unity，用 NUnit 測。旗布怎麼飄、花樣怎麼組合寫在一個共用的 `Flag.cginc`，戰場和大地圖各一個著色器負責自己的光線。字和旗徽是兩疊黑白圖，全部的旗共用。

**Tech Stack:** C# 9、NUnit、Unity 6000.7.1f1（內建管線、HLSL）、Python（Pillow、numpy、fonttools）。

**Spec:** `docs/superpowers/specs/2026-12-31-army-flags-design.md`

## Global Constraints

- 語法上限 C# 9；`Core` 和 `Art` 不能用 `UnityEngine`；測試專案把警告當錯誤。
- 註解、文件、commit 用繁體中文。只推開發分支；推 `main` 要先問使用者。
- 不改規則、扛旗與接手的方式、旗手的模型、部隊頭上的旗號、部隊卡、白樹上的字。
- 尺寸、配色、對應表照設計文件；主將旗整面放大 1.22 倍。
- 一面旗（布加杆）不超過 3,000 個三角形。
- 座標：旗的 x 往下風處、y 向上；`Art` 的模型 z 向右手邊，進 Unity 時由 `Packing` 取負。

## Review Focus

1. 小國的軍隊：沒有戰場配色，國名也不在七國裡 → 旗面用自己的國色配金邊，字看得到。→ 任務 2
2. 風剛好被扛旗的人走路抵掉，或遊戲暫停（一幀 0 秒）→ 布停在原來的方向，不會亂轉或消失。→ 任務 3
3. 玩了半小時以後 → 波浪和剛開始一樣快。→ 任務 3
4. 斜扛著破旗逃跑時全隊死光 → 整面平躺在地上，不會插進土裡。→ 任務 3
5. 以後加了新兵種 → 旗子照兵種的特性挑旗徽，不會當掉。→ 任務 2

## 檔案

| 檔案 | 負責 |
|---|---|
| `tools/build_flags.py`（新） | 畫七個旗徽和雲紋，輸出 `Assets/Resources/Art/emblems.bytes` |
| `tools/build_text.py` | 旗字改毛筆體；白樹的字另存 `sign.bytes` |
| `Assets/Scripts/Art/FlagArt.cs`（新） | 尺寸、配色、兵種對旗徽、旗布的格子、旗杆 |
| `Assets/Scripts/Art/Standard.cs` | 旗杆長度、風、波浪、布朝哪邊、倒地 |
| `Assets/Shaders/Flag.cginc`、`Flag.shader`、`RealmFlag.shader`（新） | 飄動、花樣；戰場的光；大地圖的光 |
| `Assets/Shaders/Cloth.shader` | 只剩白樹的字板，飄動拿掉 |
| `Assets/Scripts/Game/Kit.cs`、`FlagView.cs`、`RealmView.cs`、`ZhanguoGame.Realm.cs` | 圖送進顯示卡、擺旗子、點旗子 |
| `Assets/Editor/ProjectSetup.cs` | 兩份新材質，`Edition` 改 9 |
| `Assets/Scripts/Game/SelfCheck.cs` | 多拍一張近看軍旗 |
| `Tests/Core.Tests/FlagTests.cs`（新）、`StandardTests.cs` | 測試 |

---

### Task 1: 旗徽和旗字的圖

**Files:** Create `tools/build_flags.py`、`Tests/Core.Tests/FlagTests.cs`；Modify `tools/build_text.py`、`Assets/Scripts/Game/Kit.cs`

**Interfaces:**
- Produces: `emblems.bytes`：8 張 256×256 灰階，由下往上；0 到 6 依 `Emblem` 的順序，7 是一個雲紋（上下相接）。`glyphs.bytes`：`Kit.Glyphs` 每字 128×128，由下往上，字的外框置中，整格是字級的 1.12 倍。`sign.bytes`：`Kit.Sign`（「龐涓死于此樹之下」）每字 96×96，由上往下，和原本一樣。

- [x] **Step 1: 寫測試** `FlagTests.The_marks_are_drawn_with_a_clear_edge`：長度剛好 8×256×256；0 到 6 每張上墨的面積占 .08 到 .6、最外圈 4 點是空的、任兩張差異大於 .1；第 7 張最上和最下一列都是空的。`The_brush_characters_are_drawn_with_a_clear_edge`：`glyphs.bytes` 長度是 128×128 的倍數，每格上墨 .1 到 .4（筆畫多的「龐」不能糊成一團），最外圈 1 點是空的。
- [x] **Step 2: 跑，要失敗**（沒有 `emblems.bytes`；`glyphs.bytes` 的格子大小不對）：`dotnet test Tests/Core.Tests --filter FlagTests`
- [x] **Step 3: 寫 `build_flags.py`**：筆畫照給使用者看過的圖，每點 (x, y, 半寬)，曲線通過每一點。
- [x] **Step 4: 改 `build_text.py` 和 `Kit.cs`**：字型 `yujiboku/YujiBoku-Regular.ttf`，缺的字用 `lxgwwenkaitc/LXGWWenKaiTC-Bold.ttf` 加粗；`Kit.Glyphs` 拿掉只有白樹用的字，新增 `Kit.Sign`、`SignSize = 96`；`--check` 兩個檔都查。
- [x] **Step 5: 重跑兩個工具，測試和 `python3 tools/build_text.py --check` 都要過**
- [x] **Step 6: Commit**

### Task 2: 旗徽、配色、旗布、旗杆

**Files:** Create `Assets/Scripts/Art/FlagArt.cs`；Test `Tests/Core.Tests/FlagTests.cs`

**Interfaces:**
- Produces:
  - `enum Emblem { Tiger, Hound, Dragon, Bird, Plumes, Halberds, Mask }`
  - `struct Colours { int Cloth, Dark, Trim, Ink, Wood; }`
  - `struct ClothVtx { float U, V, Tail, Root, Half, Long; }`：旗面 `Tail` 是 0，`U` 從杆往外、`V` 由下往上；飄帶 `Tail` 是第幾條加一，`U` 是離根部幾成、`V` 是寬的 -1 到 1，`Root` 是接在旗面外緣多高，`Half` 是半寬（旗面高的幾成），`Long` 是長度倍數
  - `sealed class ClothMesh { ClothVtx[] V; int[] T; }`
  - `static class FlagArt`：`const double Wide = 1.30, High = 1.72, Tail = 1.5, Hang = .12, Grand = 1.22`；`int Tails(bool lead)`；`Emblem MarkOf(string type, bool lead)`；`Colours Of(string id)`；`ClothMesh Cloth(int tails)`；`MeshData Staff(Colours c, double length, double wide, double high, double big, int plumes, double thick = 1)`

- [x] **Step 1: 寫測試**
  - `Every_unit_type_has_the_mark_from_Mozi`：設計文件的對應表逐一比對 `Units.Types` 的每一種；`MarkOf(任何兵種, true)` 是 `Mask`。
  - `A_new_kind_of_unit_still_gets_a_mark`：暫時加進 `Units.Types` 的新兵種（槍矛、步行）得到 `Halberds`。
  - `Small_realms_fly_their_own_colour`：九個小國的 `Of(id).Cloth == RealmProps.Dye(id)`，字和底的亮度差大於 .35；七國的 `Cloth`、`Dark`、`Trim` 等於 `Palette.Of`，字和底的亮度差也大於 .35。
  - `The_tails_hang_side_by_side_from_the_outer_edge`：4 和 6 條；每條的 `Root ± Half` 都在 0 到 1 裡、彼此不重疊；`T` 都在範圍內；三角形不超過 700。
  - `The_staff_stands_on_the_ground_and_holds_the_whole_top_edge`：最低點 y ≥ 0；橫木伸到 `wide` 以外；手握的那一段（0 到 .85）半徑不超過 .04；有羽毛時最高點比沒有的高；杆加布不超過 3,000 個三角形。
- [x] **Step 2: 跑，要失敗**（編譯不過：沒有 `FlagArt`）
- [x] **Step 3: 寫 `FlagArt.cs`**：`MarkOf` 依序看 `Big`→龍、`Cav`→鳥、`Arm.Bow`→狗、七國的 `Elite`→虎、`Arm.Pole`→戟、其餘羽。`Staff` 的零件照給使用者看過的圖，纓和羽毛填 `Sway`。
- [x] **Step 4: 跑，要過**
- [x] **Step 5: Commit**

### Task 3: 風、波浪、倒地

**Files:** Modify `Assets/Scripts/Art/Standard.cs`；Test `Tests/Core.Tests/StandardTests.cs`

**Interfaces:**
- Consumes: 無
- Produces: `Standard.Length` 4.85／4.35／4.45；`void Blow(double windX, double windZ, double dt)`（在 `Update` 之後呼叫，Unity 的 x、z）；`double Gust`（0 到 1，倒地是 0）；`double Beat`（0 到 20π，繞一圈接得上）；`V3 Out`（旗面從杆往外的單位向量，和杆垂直）

- [x] **Step 1: 寫測試**
  - `The_waves_do_not_speed_up_during_a_long_battle`：陣風忽大忽小吹三十分鐘，每一步 `Beat` 前進的量（扣掉繞圈）不超過 6.6×dt、不小於 2.6×dt。
  - `The_cloth_streams_down_wind_and_square_to_the_pole`：站定時 `Out` 和風向的夾角小於 .1、和杆垂直；往上風處跑的騎兵比站著的 `Gust` 大。
  - `Still_air_or_a_paused_game_leaves_the_cloth_where_it_was`：風是 0 或 dt 是 0 時 `Out` 還是單位向量，和前一刻的夾角小於 .01。
  - `A_fallen_flag_lies_flat`：潰逃斜扛時全隊死光，倒下兩秒後 `Out` 的 y 小於 .02、和杆垂直，`Gust` 是 0；風從四個方向吹都一樣。
- [x] **Step 2: 跑，要失敗**
- [x] **Step 3: 實作**：風的平滑（每秒 2.2）、超過 15 公尺每秒當作瞬移，都從 `FlagView.Draw` 搬過來；`Beat += dt × (2.6 + 4 × Gust)`；倒地時 `Out` 依 `Fallen` 轉向世界的 ±z（杆往 x 倒，所以一定垂直），取和現在比較近的那邊。
- [x] **Step 4: 跑 `StandardTests`，要全過**
- [x] **Step 5: Commit**

### Task 4: 戰場的旗

**Files:** Create `Assets/Shaders/Flag.cginc`、`Assets/Shaders/Flag.shader`；Modify `Assets/Shaders/Cloth.shader`、`Assets/Shaders/Zhanguo.cginc`、`Assets/Scripts/Game/Kit.cs`、`Assets/Scripts/Game/FlagView.cs`、`Assets/Editor/ProjectSetup.cs`

**Interfaces:**
- Consumes: 任務 1 的圖、任務 2 的 `FlagArt`、任務 3 的 `Standard`
- Produces:
  - `Kit.Flags()`：第一次叫時把兩疊圖放進全域貼圖 `_ZgGlyphs`、`_ZgMarks`；`Kit.Cloth(ClothMesh) → Mesh`（`uv0` 是 U、V、Tail、Root，`uv1` 是 Half、Long）；`Kit.Dress(MaterialPropertyBlock, Colours, char, Emblem? mark, float em, float down)` 填顏色、字、旗徽（`null` 是沒有）、字級、字的中心離上緣多遠
  - `Flag.cginc`：屬性 `_Form`（寬、高、飄帶長、亂數）、`_Air`（Gust、Beat、Fallen、Torn）、`_Cloth _Dark _Trim _Ink`、`_Mark`（字、旗徽、字級、字的高度）；`void FgPlace(FgIn v, out float3 p, out float3 n, out float4 on)`；`float FgCut(float4 on)` 小於 0 沒有布；`float3 FgPaint(float4 on, float flip)`；`float FgBack()` 看到背面是 1
  - `Zhanguo.cginc` 的 `ZgTorn` 拿掉，破旗改由 `Flag.cginc` 的 `FgTorn` 算：舊的撕法會留下懸在半空的碎布

- [x] **Step 1: 寫 `Flag.cginc` 和 `Flag.shader`**：形狀照設計的公式，`t` 全部換成 `Beat` 的倍數（1.1、1、.5，都是 .1 的倍數才繞得回來）。光是 `色 × (天光地光 + .28 × 天光 + 日光 × 影子 × max(n·l, −.62 n·l))`，影子那一輪的法線一律翻向太陽。
- [x] **Step 2: 在這裡把真的著色器編過並畫出來**：glslang 編 HLSL、spirv-cross 轉成 WebGL2，用 `FlagArt` 匯出的格子，和給使用者看過的圖比。
- [x] **Step 3: 改 `FlagView`**：杆和布一起繞杆轉（布是杆的子物件），主將的布放大 `Grand`；`Cloth.shader` 拿掉飄動；`ProjectSetup` 加 `Material("Flag", "Zhanguo/Flag")`。
- [x] **Step 4: 不用 Unity 的編譯檢查要過，`dotnet test` 要過**
- [x] **Step 5: Commit**

### Task 5: 大地圖的旗

**Files:** Create `Assets/Shaders/RealmFlag.shader`；Modify `Assets/Scripts/Game/RealmView.cs`、`Assets/Scripts/Game/ZhanguoGame.Realm.cs`、`Assets/Scripts/Art/RealmProps.cs`、`Assets/Editor/ProjectSetup.cs`

**Interfaces:**
- Consumes: 任務 4 的 `Kit.Flags`、`Kit.Cloth`、`Kit.Dress`、`Flag.cginc`；任務 2 的 `FlagArt.Staff`

- [x] **Step 1: `RealmFlag.shader`**：同一份 `Flag.cginc`，光線照 `RealmThing.shader`，布會透光。
- [x] **Step 2: `RealmView`**：旗用公尺做成小旗（杆 2.05 公尺，旗面 1×1，字級 .84，不放旗徽，飄帶 .65；旗面做小，邊和杆子相對就粗，遠看才清楚），整面放大到 `High`。每一面都和畫面平行，杆子往後仰鏡頭俯角的 .7，從上往下看字才不會被壓扁，兩側的也不會往外倒；`Bend`、`Cloth`、`RealmProps.Pole`、`RealmCloth` 材質刪掉。人數寫在杆子底下，壓到城名就往右挪到同一排，不蓋住旗面。
- [x] **Step 3: 點得到的範圍跟著旗面加寬**（`HostUnder` 的 .26 改 .34，高度改用杆頂的實際位置；點人數也算）。
- [x] **Step 4: 編譯檢查、用真的著色器畫 25 到 50 點高的旗，字要認得出來**
- [x] **Step 5: Commit**

### Task 6: 真的打包來看

**Files:** Modify `Assets/Scripts/Game/SelfCheck.cs`、`README.md`、`docs/models.md`、`docs/strategy-map/plan.md`；暫時的 `.github/workflows/preview.yml`

- [x] **Step 1: `SelfCheck` 加 `Shot("53-flag")`**：開戰前近看主將的旗和旁邊幾隊。
- [x] **Step 2: 全部測試、編譯檢查、`build_text.py --check`**
- [x] **Step 3: 推開發分支，用暫時的 `preview.yml` 打包，從紀錄取出截圖**；看：正面、背面、逆光、潰逃、倒地、大地圖遠近、夜戰的馬陵。
- [x] **Step 4: 不對的地方修好再打包一次**
- [x] **Step 5: 改文件，刪掉 `preview.yml`，推**
- [x] **Step 6: 截圖傳給使用者，問要不要併進 `main`**

### Task 7: 併進 `main`

寫計畫之後 `main` 多了大地圖第二到第四階段，併進來時要一起改的：

- [x] **Step 1: 旗字補齊**：武將名冊有六十幾個人，用完還會湊出虛構的人，名字的第一個字都要在 `Kit.Glyphs`（28 → 85 字），不然主將旗是空白的。`FlagTests.Every_name_that_can_fly_on_a_flag_has_its_character` 拿名冊來對。圖裡沒有的字留白，不畫成別的字。
- [x] **Step 2: 大地圖的旗布補影子**：`RealmThing.shader` 多了畫影子的一遍，`RealmFlag.shader` 照樣補上。
- [x] **Step 3: 牌子互相讓開**：`FlagBox` 改用杆頂的位置（點選、資源地的小牌、新手引導的金框都用它）；先擺資源地的小牌，再擺軍隊的人數。
- [x] **Step 4: 白樹的字用 `main` 的**（墨貼在樹幹上），`sign.bytes`、`Cloth.shader` 拿掉。
- [x] **Step 5: 再打包看一次，全部測試過，推 `main`**
