# 戰略大地圖第六階段之二：說客計謀 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 可以派人到別國用計：離間武將、招攬不滿的人、散布流言、挑撥兩國。成不成看得到機會和怎麼算的，失手會被抓。電腦各國也會用，也會對玩家用。

**做法：** 用計的人就是使者，計掛在他身上（`Hero.Plot`、`Aim`、`Purse`），換季時和到任的人一起見分曉。機會和態度、忠誠一樣是一張「一項一項加起來」的表，規則、介面、電腦讀同一張。電腦把每一種計折成金來比，和史事、談判同一個做法。

**技術：** C# 9、NUnit（net8.0）、Unity UI Toolkit。

**規格：** `docs/strategy-map/plan.md` 4.6 最後一行和第 6 節 6b。畫面在 6d，第二個開局在 6c，這一份不做。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。Game 用不到 Core 的 internal。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則先寫測試再實作。推之前四份測試全過；改過介面文字要重跑 `python3 tools/build_text.py`。
- 戰鬥規則和士兵模型不動。只推 `claude/strategy-map`；整階段做完、檢查都過了才推 `main`。
- 不多給電腦錢，不讓電腦偷看：電腦只看玩家在介面上也看得到的數字。
- 要讀得到版本 1 到 5 的存檔。

### 史實根據

- 「陰遣謀士齎持金玉以游說諸侯，諸侯名士可下以財者，厚遺結之……離其君臣之計」（《史記·李斯列傳》）：招攬、離間。
- 秦使人行千金於趙為反間，趙以趙括代廉頗（《史記·白起王翦列傳》）；田單縱反間於燕，燕以騎劫代樂毅（《史記·田單列傳》）：離間。
- 張儀說楚絕齊（《史記·張儀列傳》）：挑撥。
- 「商君之法，舍人無驗者坐之」（《史記·商君列傳》）：推行連坐的國家，外來的人藏不住。

### 數值（起始值，要用電腦互打調；調過的回寫 plan.md）

**誰去**：沒有差事的人，或已經在那裡的使者。一國對一國，同一時間只有一個人在。打仗時使者進不去，但是可以派人潛入用計，用完就回來；和平時用完計留下來當使者。小國、自己人（同盟、主從、一起合縱）不能用計。

**什麼時候見分曉**：下一季開始時，和使者到任同一步。

| 計 | 對象 | 花費 | 成功 | 本來的機會 |
|---|---|---|---|---|
| 離間 | 一個武將 | 200 金 | 他的忠誠少 20 ＋ 智 ÷ 5 | 50 |
| 招攬 | 忠誠 50 以下的武將 | 用他要花的兩倍（`Fee` × 2） | 他來替我們做事，忠誠 60，兵和城留在原地；那一國態度 −10 | 40 |
| 流言 | 一座城 | 100 ＋ 戶數 ÷ 40 | 民心少 12 ＋ 智 ÷ 12；同一座城一年一次 | 60 |
| 挑撥 | 另一個大國 | 200 金 | 兩國互相的態度各少 20 ＋ 智 ÷ 5 | 45 |

**機會**（加起來夾在 5% 到 90%）：

| 項目 | 點數 |
|---|---|
| 說客的智 | （智 − 50）÷ 2 |
| 善謀 | +5 |
| 已經在那裡當使者 | +10 |
| 離間：他的忠誠 | −（忠誠 − 50）÷ 2 |
| 招攬：他的忠誠 | 30 − 忠誠 |
| 招攬：他是我國人／他是那一國的人 | +15／−15 |
| 流言：郡守的智 | −（智 − 50）÷ 2；沒有郡守 +10 |
| 挑撥：兩國的交情 | −（兩邊態度相加）÷ 8 |
| 離間、招攬、挑撥：對方都城裡最有智的人 | −（智 − 50）÷ 3，智不到 50 不算 |
| 對方推行了連坐 | −15 |
| 對方剛抓過說客，查得緊 | −20，一年 |

**失手**：那一國對我們態度 −15，我們的信用 −5；說客有一半機會被關起來，另一半被趕回來；那一國查得緊一年。金拿不回來。

**白跑**：見分曉以前對象沒了（死了、換了國家、城換了主人、忠誠回到 50 以上、兩國打起來了），人照樣留下或回來，金帶回來。自己召回也是。

**電腦**（量過以後改的）：用計和守城、帶兵一樣是一件差事，值多少金就和守城比，最划算的人去，一季最多派一個。只對在打的、打算打的、一國獨大的、態度 −30 以下的國家用。值多少金 × 機會 − 花費 − 失手要賠的，大於 0 才做；手上至少留 100 金。

## Review Focus

1. 說客上路以後局勢變了：他死了、被俘、被召回、那一國亡了、兩國停戰或開戰、對象換了國家。不能丟例外、不能把金變不見、也不能對著不在的人生效。
2. 靠計謀佔大便宜：季季招攬電腦的名將、用流言讓電腦的城一座座叛變再撿走、讀檔重擲。要有代價或上限。
3. 對玩家用的計：玩家看得到發生了什麼、知道怎麼防，不會覺得莫名其妙少了一個人。
4. 舊存檔（版本 1 到 5）和改壞的存檔：說客身上的計對不上人、城、國。
5. 表單：沒有人可以派、沒有可以招攬的人、錢不夠、正在等電腦行動時打開，都說得出原因、關得掉。

---

### Task 1：計的資料、機會、命令

**Files:** Create `Assets/Scripts/Core/Campaign/World.Plots.cs`；Modify `Hero.cs`（`Plot`、`Aim`、`Purse`）、`World.cs`（`Town.Rumor`、`Realm.Wary`）、`World.Heroes.cs`（`Idle`、`Appoint`、`Fits`）、`World.Courts.cs`（`Dispatch`、`Recall`）；Test `PlotTests.cs`

**Interfaces — Produces:**
```csharp
public static class Plots { public const int Divide = 1, Court = 2, Rumor = 3, Discord = 4; public static readonly (string Name, string Gives)[] All; }
// Hero：
public int Plot; public string Aim; public int Purse;      // 身上的計、對誰（人名、城的編號、國）、帶了多少金；沒有是 0、null、0
// World：
public IEnumerable<string> Aims(string by, string at, int plot);      // 可以選的對象
public int PriceOf(string at, int plot, string aim);
public List<(string Why, int Points)> Chances(Hero h, string at, int plot, string aim);
public int Likely(Hero h, string at, int plot, string aim);           // 5 到 90
public string NoPlot(Hero h, string at, int plot, string aim);        // 為什麼不行，null 是可以
public string Scheme(Hero h, string at, int plot, string aim);
```

- [ ] 測試：沒有差事的人和在那裡的使者可以，帶兵的、守城的、路上的、第二個人不行；小國、自己人、錢不夠、不認得的對象不行，說得出原因；下令就扣金、人動身、`Aim` 記著；打仗時也派得去；機會照表一項一項加、夾在 5 到 90；連坐、都城裡的智者、查得緊、熟門熟路各有一項；召回把金帶回來；存檔前後一樣。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 2：見分曉

**Files:** Modify `World.Plots.cs`、`World.Heroes.cs`（`Report`）；Test `PlotTests.cs`

**Interfaces — Produces:** `private void Carry(Hero h)`；`internal static bool Lucky`（測試不用它，直接挑種子）。

- [ ] 測試：四種計成功的效果照表上的數字；招攬來的人下一季才到都城、他的軍隊還在原來的國家；流言一年一次；失手的態度、信用、查得緊照表，說客不是被關就是在回家的路上；和平時成功就留下來當使者，打仗時就回來；對象沒了就白跑、金帶回來（五種情況各一個斷言）；玩家是受害的一方也看得到消息，失手的寫明是哪一國派的；同一個種子結果一樣。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 3：存檔版本 6

**Files:** Modify `SaveFile.cs`；Create `Tests/Core.Tests/save-v5.txt`（用 6a 的程式玩 60 季寫出來）；Test `SaveFileTests.cs`

- [ ] 測試：版本 6 寫讀一樣（有人在路上用計、有城剛傳過流言、有國家查得緊）；`save-v5` 讀得進來；計對不上人、城、國的存檔說讀不了，不當掉；亂改一個字 300 次不當掉。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 4：電腦用計

**Files:** Create `Assets/Scripts/Core/Campaign/Regent.Plots.cs`；Modify `Regent.Court.cs`（`Embassy` 之後）；Modify `tools/campaign/Program.cs`（數每種計用了幾次、成了幾次）；Test `PlotTests.cs`

**Interfaces — Produces:** `internal static double Spite(World w, string realm, string at, int plot, string aim)`（成功值多少金）；`private static void Intrigue(World w, Realm r)`。

- [ ] 測試：在打的敵將忠誠低會去招攬；快叛變的故土會去傳流言；盟友不會被用計；手上剩不到 100 金不做；沒有人可以派就不做；玩 20 局不出錯，四種都用過，成功率在三成到七成之間。
- [ ] 失敗 → 實作 → 通過 → 提交。
- [ ] 量 160 局：不出錯、最慢一季不比 6a 慢一成以上；沒有一國第一名的比例掉一半以上；每局用計 20 到 60 次。替身玩家加上「季季用計」的版本，稱霸率不比不用的高出一倍。

### Task 5：表單

**Files:** Create `Assets/Scripts/Game/Hud.Plots.cs`；Modify `Hud.Courts.cs`（使者那一行）、`Hud.Heroes.cs`（差事、忠誠的說明）、`SelfCheck.cs`；字型

- 「外交」→ 一國 →「使者」那一行多一顆「用計」。打仗時寫「派人潛入」。
- 表單：上面挑誰去（已經有使者就是他），中間四種計，下面一列一列的對象：名字、現在的忠誠／民心／交情、機會、花費、「動手」。移到哪一列，最下面就一項一項寫機會怎麼來的。
- 武將表單寫「正在魏國離間龐涓，下一季見分曉」。忠誠 50 以下寫「別國可能來招攬」。
- [ ] 自動檢查多一張截圖（`-tales` 那一份），`release.yml` 的張數跟著改。

### Task 6：文件、審查、發佈

- [ ] `plan.md` 4.6 寫規則和量到的數字，第 5 節寫新檔案；README 補一句。
- [ ] 整個分支審查一次，一次修完，發佈，確認成功。
