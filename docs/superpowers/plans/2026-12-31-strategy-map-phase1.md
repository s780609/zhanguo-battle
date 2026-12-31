# 戰略大地圖第一階段施工計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 做出一版能玩完一局的大地圖：前 350 年開局、自由行軍、招兵、三種建設、圍城、兩軍相遇進戰場、電腦六國、存檔。

**Architecture:** 規則全部在 `Core/Campaign`，不碰 Unity。玩家和電腦都對 `World` 下同樣的命令，`World` 檢查合不合法。先把規則和電腦做到能自己玩完幾十局，再做畫面。

**Tech Stack:** C# 9、NUnit、Unity 6000.7.1f1（UI Toolkit）。

**Spec:** `docs/strategy-map/plan.md`（第 3、4 節與第 6 節的第一階段）

## Global Constraints

- 語法上限 C# 9；`Core` 和 `Art` 不能用 `UnityEngine`；測試專案把警告當錯誤。
- 註解、文件、commit 用繁體中文。只推 `claude/strategy-map`；推 `main` 要先問使用者。
- 不改戰鬥規則。`Army.cs`、`Battle.cs` 只加東西，自由會戰和馬陵的結果必須一模一樣（`golden.json` 的測試照過）。
- 座標單位是公里：x 向東，z 向南，和戰場一致。一格 10 公里。
- 一季 100 點：道路每公里 1 點、山路 1.8、渡河或沿江 1.5、平地 1/0.7、丘陵 1/0.4；高山、大河、海過不去。控制範圍 25 公里。
- 收入：都城 250、一般城 120、小國的城 60。農田 +40／90／150。兵營每季 2／3／4 隊，沒有是 1。圍城撐 2／3／4／6 季（沒牆、一、二、三級）。強攻時守方戰力 ×1.3／1.5／1.8／2.2。
- 建設花費與工期：農田、兵營 200／400／700；城牆 150／350／600；都是 1／2／3 季。
- 每軍最多 10 隊加將軍隊；軍隊數上限是 2 + 城數 ÷ 4（捨去小數）。
- 補員：自己城裡每季兩成，自己領土一成，按比例付招募價。欠維護費時不能招、不能蓋，每季逃兵一成。
- 亂數只用 `Dice`，不用 `System.Random`；同樣的存檔加同樣的命令要得到同樣的結果。

## Review Focus

1. 軍隊站的城被別人攻下，或國界在腳下改變（停戰成立）：軍隊要能走回家，不能永遠卡住。→ 任務 5
2. 一支打到剩零隊、只有將軍隊，或城裡同時有兩支軍隊時開戰：不當掉，也不會有軍隊憑空消失。→ 任務 6
3. 打到一半關掉遊戲再讀檔：回到這場仗開打之前。→ 任務 9、15
4. 存檔被截斷、是別的版本、或被手改過：顯示讀不了，遊戲照常。→ 任務 9
5. 玩家亡國，或電腦回合中玩家同時被兩國攻擊：依序處理完，不漏掉也不卡住。→ 任務 10

## 檔案

| 檔案 | 負責 |
|---|---|
| `Core/Campaign/Atlas.cs` | 城、關、路、山、河、海的資料，前 350 年的歸屬 |
| `Core/Campaign/Terrain.cs` | 由 `Atlas` 算出細網格：地形、走一格的花費、歸哪座城 |
| `Core/Campaign/Marching.cs` | 移動範圍、尋路、分季 |
| `Core/Campaign/Dice.cs` | 存得下狀態的亂數 |
| `Core/Campaign/World.cs` | 全部狀態與查詢，只有公開欄位和清單 |
| `Core/Campaign/World.Orders.cs` | 命令：移動、招募、建設、宣戰、停戰、圍城的選擇 |
| `Core/Campaign/World.Season.cs` | 一季的結算與勝負 |
| `Core/Campaign/Clash.cs` | 一場待打的仗：誰對誰、哪張戰場、把結果帶回 |
| `Core/Campaign/Odds.cs` | 自動結算 |
| `Core/Campaign/Regent.cs` | 電腦國家 |
| `Core/Campaign/SaveFile.cs` | 狀態與文字互轉 |
| `Art/RealmArt.cs` | 大地圖的地形、城、領土染色 |
| `Game/RealmView.cs`、`RealmControls.cs`、`RealmHud.cs` | 畫、操作、面板 |
| `tools/campaign/` | 畫出規則地圖；讓七國自己玩很多局 |

---

### Task 1: 地圖資料與細網格

**Files:** Create `Assets/Scripts/Core/Campaign/Atlas.cs`、`Terrain.cs`；Test `Tests/Core.Tests/TerrainTests.cs`

**Interfaces — Produces:**
```csharp
public enum PlaceKind { Capital, City, Pass }
public sealed class Place { public int Id; public string Name; public PlaceKind Kind; public double X, Z; public bool Town => Kind != PlaceKind.Pass; }
public static class Atlas { public static readonly Place[] Places; public static Place Of(string name); public static readonly (int A, int B, Way Way)[] Roads; public static readonly Dictionary<string, string[]> Start350; }  // 國代號 → 城名，第一座是都城；小國代號 zhou song wey lu zhongshan yue yiqu shu ba
public enum Way { Flat, Mountain, Water }
public enum Land : byte { Sea, Peak, River, Hill, Plain, Road, Trail, Ferry }
public sealed class Terrain { public const double Cell = 10; public readonly int W, H; public readonly Land[] Lands; public readonly int[] Region; // 歸哪座城，-1 是荒野
  public static Terrain Shared; public int At(double x, double z); public (double X, double Z) Center(int cell); public double Cost(int cell); /* 每公里幾點，過不去是無限大 */ }
```

- [x] 測試：40 座城、9 個關津，`Start350` 每座城恰好出現一次；每個地點都在走得過的格子上；從咸陽走得到每一個地點；把函谷和石牛道的格子周圍 25 公里堵住後，咸陽到宜陽的最短花費至少變成 1.5 倍、雍到不了成都（除非繞江州）；`Region` 裡每座城自己那格歸自己。
- [x] 跑 `dotnet test Tests/Core.Tests --filter TerrainTests`，確認失敗。
- [x] 實作。河和路用「四方相連」的格子畫，斜走才穿不過河；路壓過山與河，山路是 `Trail`，水路和路過河的那格是 `Ferry`。`Region` 用每座城同時往外走的花費決定，超過 350 點是荒野。
- [x] 測試通過，提交。

### Task 2: 自由行軍

**Files:** Create `Marching.cs`、`tools/campaign/{campaign.csproj,Program.cs}`；Test `MarchingTests.cs`

**Interfaces — Produces:**
```csharp
public enum Entry { Free, Stop, Shut }   // Stop：走得進去，但這一季到此為止
public static class Marching {
  public const double Season = 100, Zone = 25;
  public static Dictionary<int, double> Reach(Terrain t, int from, double points, Func<int, Entry> rule);
  public static List<int> Path(Terrain t, int from, int to, Func<int, Entry> rule);   // 不含起點；到不了是 null
  public static int Advance(Terrain t, int from, List<int> path, double points, Func<int, Entry> rule, out double left);   // 走到第幾步
  public static int Seasons(Terrain t, int from, List<int> path); }
```

- [x] 測試：範圍內每一格的花費不超過點數；高山、河、海不在範圍裡；`Stop` 的格子走得進但不能從它再往外；`Shut` 不能進；`Path` 分季走完的總花費等於 `Reach` 的花費（誤差 1e-6）；新鄭到大梁 1 季、大梁到邯鄲 3–5 季、咸陽到大梁 6–9 季、雍到成都 9–13 季；全圖尋路一次 50 毫秒內。
- [x] 確認失敗 → 實作（Dijkstra 加二元堆積；斜走要至少一側走得過）→ 通過。
- [x] `tools/campaign -- map 輸出.html` 畫出網格、領土和指定城出發的移動範圍，截圖給使用者看遠近合不合適。提交。

### Task 2b: 樹林

使用者要求地圖有樹林。`Terrain.Wood` 標出有樹林的格子（`Atlas.Woods`，位置是示意）：平地 1/0.5、丘陵 1/0.3，路不受影響。林中開戰的戰場挑樹多的平原圖。

- [x] 測試 → 失敗 → 實作 → 通過 → 提交。

### Task 3: 狀態與一季的收支

**Files:** Create `Dice.cs`、`World.cs`、`World.Season.cs`；Test `WorldTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Dice { public ulong State; public Dice(ulong seed); public double Next(); }
public sealed class Troop { public int Id; public string Type; public int N; }           // Full => Army.UnitSize(Type)
public sealed class Host { public int Id, Cell, Guard = 32, Siege = -1; public string Realm, General; public double Points; public bool Withdrew; public List<Troop> Troops; public List<int> Route; }
public sealed class Town { public int Place, Farm, Camp, Wall, Building, Due, Stores, Taken; public string Realm; public List<Troop> Watch, Coming; }   // Building：0 無 1 農田 2 兵營 3 城牆
public sealed class Realm { public string Id, General; public bool Minor; public int Gold; public bool Dead; }
public sealed partial class World { public int Season, NextId, Turn, Streak; public string Player; public ulong Seed; public List<Realm> Realms; public List<Host> Hosts; public List<Town> Towns; public List<Pact> Pacts;
  public static World Open(string player, ulong seed); public int Income(string realm); public int Upkeep(string realm); public void EndSeason(); public string Date { get; } }
```

- [x] 測試：秦開局收入 610、燕 490；`Date` 第 0 季是「前 350 年 春」、第 4 季是「前 349 年 春」、第 119 季是「前 321 年 冬」；欠維護費時每隊少一成且 `Gold` 不低於 0；自己城裡 40 人的戟兵一季補 16 人並扣 20 金；佔領後四季收入減半；七大國都城開局兵營二級，小國都城有一支 700 金以內的軍隊。
- [x] 失敗 → 實作 → 通過 → 提交。

### Task 4: 招募與建設

**Files:** Create `World.Orders.cs`；Test `OrdersTests.cs`

**Interfaces — Produces:** 所有命令回傳 `string`，null 是成功，否則是給玩家看的理由。
```csharp
public string Hire(int town, string type); public string Dismiss(int host, int troop); public string Build(int town, int kind); public string Raise(int town);   // 在城裡新立一軍
```

- [x] 測試：沒兵營時招騎兵被拒；兵營二級才能招本國特色兵；這季名額用完被拒；新兵下一季才到、直接加入城裡的軍隊，沒有軍隊就留在 `Coming`；軍隊滿 10 隊被拒；錢不夠被拒且不扣錢；農田三級要 200、400、700 金與 1、2、3 季；蓋到一半城被佔就停工並退掉進度；軍隊數到上限時 `Raise` 被拒。
- [x] 失敗 → 實作 → 通過 → 提交。

### Task 5: 宣戰、國界與移動

**Interfaces — Produces:**
```csharp
public sealed class Pact { public string A, B; public int War = -1, TruceUntil; }   // War：哪一季起可以開打，-1 是和平
public string Declare(string by, string on); public string OfferTruce(string by, string to); public bool Hostile(string a, string b);
public string March(int host, int cell); public Entry Rule(Host h, int cell); public Dictionary<int,double> Reach(int host);
```

- [x] 測試：宣戰當季不能進對方地界，下一季可以；停戰後 8 季內不能再宣戰；走進敵軍 25 公里內停下、點數歸零；下一季可以退開或攻擊，不能穿過；有敵軍守的函谷過不去；沒開戰的國家進不去；停戰時人在對方境內，`Rule` 放行往自己領土的路，三季內沒離開就送回最近的己方城；多季路線每季自動續走，前面被擋就停下並清掉路線。
- [x] 失敗 → 實作 → 通過 → 提交。

### Task 6: 交戰、圍城與佔城

**Files:** Create `Clash.cs`；Test `SiegeTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Side { public string Realm, General; public int Host = -1, Town = -1, Guard; public List<Troop> Troops; }
public sealed class Clash { public Side[] Sides; public bool Storm; public double Wall = 1; public string Field; }   // Field 例："pass:1234"，由格子決定
public sealed class Outcome { public bool Won; public int[][] Left; public int[] Guard; public bool[] LeadAlive; }
public Clash Attack(int host, int target); public Clash Storm(int host); public string Besiege(int host, int town); public void Settle(Clash c, Outcome o); public string Withdraw(Clash c);
```

- [x] 測試：沒牆的城圍 2 季、三級牆 6 季後守軍出城決戰；守方戰力不到攻方三分之一就投降；攻方走開圍城解除、存糧回滿；守方出場是駐軍加守軍取前 10 隊，沒上場的留在城裡；勝方損失三成歸隊、敗方一成；敗方退到最近的己方城，走不到就消滅；城被佔時建設各降一級；零隊只有將軍隊也能開戰；同一格的山口用 `pass`、渡口用 `river`、其餘 `plain`，每次相同。
- [x] 失敗 → 實作 → 通過 → 提交。

### Task 7: 接上現有戰場

**Files:** Modify `Army.cs`、`Battle.cs`；Create `Clash.Battle.cs`；Test `ClashBattleTests.cs`。動手前先 `git fetch`，合進最新的 `main`，並告訴戰鬥 session。

戰鬥 session 沒有做這三項，由這裡做。`main` 從 v2.0.22 起多了 `Officers.cs`（玩家沒下令時部隊長自己行動），脫離接戰也變慢（步兵約 9–15 秒、騎兵約 9 秒，見 `Pace.BreakFoot`、`BreakCav`、`BreakMost`）。`Retreat` 之後部隊長不能把隊伍拉回去打，要有測試。

**Interfaces — Produces:** `Squad.Id`、`Unit.Id`、`UnitResult.Id`、`UnitResult.Pinned`（正被近身纏住的人數）；`Army.Deploy(string id, int side, IList<(int Id, string Type, int N)> troops, string general, int guard)`；`Battle.Retreat(int side)`；`Scenario Clash.Open()`、`Outcome Clash.Read(Battle w)`。

- [x] 測試：原本的 `Deploy` 輸出不變；40 人的戟兵上場就是 40 人；楚在大地圖沒有免費的後戟；結果用 `Id` 對得回原隊伍；`Retreat` 後那一方判負，沒被纏住的全數帶回、被纏住的帶回一半；勝方的歸隊比例照任務 6。
- [x] 失敗 → 實作 → 全部測試通過（包含舊的）→ 提交。

### Task 8: 自動結算

**Files:** Create `Odds.cs`、Modify `tools/campaign`；Test `OddsTests.cs`

**Interfaces — Produces:** `static double Odds.Chance(Clash c)`（0–1，Sides[0] 勝率）；`static Outcome Odds.Roll(Clash c, Dice d)`。

- [x] `tools/campaign -- odds 200` 產生 200 組不同編制、軍費比 1：1 到 1：2、含不滿編的對手，每組真打 10 次，印出勝率與剩餘兵力的平均誤差。
- [x] 測試：同樣的 `Dice` 得到同樣的結果；多一隊不會讓勝率變低；牆越高攻方勝率越低；1,000 金對 1,500 金勝率低於 5%。
- [x] 用工具的資料擬合，直到勝率和剩餘兵力的平均誤差都在 10 個百分點內 → 提交。

### Task 9: 存檔

**Files:** Create `SaveFile.cs`；Test `SaveFileTests.cs`

**Interfaces — Produces:** `static string SaveFile.Write(World w)`；`static World SaveFile.Read(string text, out string why)`，讀不了回傳 null 和給玩家看的原因。第一行是 `ZHANGUO 1`。

- [x] 測試：玩 20 季的局面寫出再讀入，再寫出完全相同；讀回後繼續玩 10 季和沒存檔的結果相同；待打的仗也存得回來；空檔、截斷一半、版本 99、不存在的城或兵種都回傳 null 且 `why` 有字，不丟例外。
- [x] 失敗 → 實作 → 通過 → 提交。

### Task 10: 電腦國家與整局對打

**Files:** Create `Regent.cs`；Modify `tools/campaign`；Test `RegentTests.cs`

**Interfaces — Produces:** `Regent.Step(World w)`：讓目前的電腦國家走一步，遇到玩家要打的仗就把它放進 `World.Pending` 後停下；`bool World.PlayerTurn`；`Ending World.End`（`None, Hegemon, Unified, Fallen, TimeUp`）。

- [x] 測試：敵軍圍城時會去救；勝算低於六成不主動進攻；不把都城放空；一局 120 季跑完有結局且沒有例外；沒有軍隊來回晃超過 6 季；稱霸要連續 4 季 16 城且含另外兩座大國都城；兩國同季攻打玩家時產生兩場待打的仗，依序處理；玩家亡國是 `Fallen`。
- [x] 失敗 → 實作 → 通過。
- [x] `tools/campaign -- play 50`：沒有例外、沒有一國拿第一超過四成、前 20 季至少三國打過仗、六國一季合計 1 秒內。達不到就調 `Global Constraints` 的收入、距離或電腦的偏好，改了要回寫設計文件 → 提交。

### Task 11: 大地圖的樣子

使用者的要求：地圖要看得出山脈、樹林、隘口等地形；以《Total War：三國》的戰略大地圖為參考，**做到它那種寫實程度**，不照戰場的低多邊形做。

**Files:** Create `Art/RealmArt.cs`（幾何體與地表資料，不碰 Unity）、`Resources/Realm*.shader`（地表、水、樹）；Test `RealmArtTests.cs`

**Interfaces — Produces:** `static float[] RealmArt.Heights(Terrain t, int w, int h)`（高度圖）、`Splat(Terrain t, …)`（每點的草、林地、岩、土、沙、雪、田、路的比例）、`Trees(Terrain t)`（每棵樹的位置與大小）、`Water(Terrain t)`、`Rgb[] Tint(World w)`（領土染色）。

- [x] 測試：城和路的高度低於旁邊的山；隘口是兩山之間的低口；河往下游不會往高處流；沒有 NaN；樹只長在 `Wood` 的格子，不壓到城和路。
- [x] 地形：高度圖由山脊線加侵蝕後的細紋產生，山有稜線與沖溝，不是一格一格的方塊。
- [x] 地表：多層材質依坡度、高度、樹林、田地混合，近看有細節法線，遠看不重複；高山有雪。
- [x] 水：河和海有流動的法線、深淺與岸邊淺灘。樹林成片，用大量重複繪製，遠處換成簡化的樹。
- [x] 光影：太陽影子、環境遮蔽、遠處霧氣；拉遠時漸漸換成領土染色。
- [x] 城、關城、樹的寫實模型與貼圖列成清單交給做模型的 session；沒到之前用現有的代替。
- [x] 提交，並把截圖給使用者看過再往下做。

### Task 12: 畫面與操作

**Files:** Create `RealmView.cs`、`RealmControls.cs`；Modify `ZhanguoGame.cs`（`Phase` 加 `Realm`）、`CameraRig.cs` 只透過 `Reach*` 欄位設定範圍

- [x] 左鍵選城、選軍；選到軍隊時亮出 `World.Reach`；滑鼠移到地上預覽路線與季數；右鍵移動或進攻；Tab 下一支沒動的軍隊；Enter 結束這一季。
- [x] 拉遠時領土染色與城名，城名重疊時讓都城優先；軍旗用現有 `Standard`。把新姓氏加進 `Kit.Glyphs`，重跑 `tools/build_text.py`。提交。

### Task 13: 面板

**Files:** Create `RealmHud.cs`；Modify `Menus.cs`（主選單加「戰國爭雄」與選國頁）

- [x] 上方：國、年份季節、金與收支明細。城面板：招募（沿用 `Cards`）、建設、守軍。軍隊面板：編制、補員、維護。列國面板：宣戰、停戰。命令被拒時顯示 `World` 回傳的理由。虛構主將標「虛構」。
- [x] 結束這一季前列出沒動的軍隊、沒在蓋的城、被圍的城。提交。

### Task 14: 從大地圖開戰再回來

**Files:** Modify `ZhanguoGame.cs`、`Hud.cs`、`Menus.cs`

- [x] 開戰前畫面：兩軍編制、地形、`Odds.Chance`、親自指揮／自動結算／撤退。
- [x] `Finish()` 在大地圖的仗改走 `Clash.Read` → `World.Settle` → 戰果頁 → 回地圖。戰場暫停選單在大地圖的仗多一個「撤退」。自由會戰與馬陵流程不變。提交。

### Task 15: 存讀檔介面

- [x] 檔案放 `Application.persistentDataPath/saves`，先寫 `.tmp` 再換名。每季自動存，留最近 3 份；10 個手動欄位；親自指揮前自動存。主選單有存檔時顯示「繼續」。壞檔顯示原因並留在選單。提交。

### Task 16: 自動檢查與文件

- [x] `SelfCheck` 加：開新局 → 招兵 → 移動 → 打一場 → 回地圖 → 存檔 → 讀檔，三張截圖；`release.yml` 的截圖張數由 8 改成 11。
- [x] `README.md` 補位置表、規則與工具；全部測試、字型檢查通過。
- [x] 問使用者同意後才推 `main`，並確認那一版真的發佈成功。（v2.0.31）
