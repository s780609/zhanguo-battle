# 戰略大地圖第二階段：建設與民生 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 城不再只有三種建設。每座城有人口和民心，國庫除了金還有糧，四季有差別，地圖上有可以搶的資源地；治理得好會變強，搶得太快會叛變。

**做法：** 規則全部放在 `Core/Campaign`，玩家和電腦用同樣的命令。每個數字都能列出「怎麼算出來的」給介面用（`Earn`、`Causes`、`Ledger`），加總一定等於實際變動。

**技術：** C# 9、NUnit（net8.0）、Unity UI Toolkit。

**規格：** `docs/strategy-map/plan.md` 的 4.1（資源地）、4.2、4.7、4.8、第 6 節第二階段。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則先寫測試再實作。推之前四份測試全過；改過介面文字要重跑 `python3 tools/build_text.py`。
- 戰鬥規則和士兵模型不動。只推 `claude/strategy-map`；整階段做完、檢查都過了才推 `main`。
- 不多給電腦錢，不讓電腦偷看。一個電腦國家一季 0.1 秒內想完。
- 要讀得到第一階段的存檔（版本 1）。
- 只做這一階段：補給、冬季行軍、武將能力、變法、外交態度都不做。

### 數值（起始值，要用電腦互打調；調過的回寫 plan.md）

| 項目 | 數值 |
|---|---|
| 開局人口 | 都城 4,000 戶、一般城 1,920 戶 |
| 人口上限 | 都城 5,000、一般城 2,400，農田每級 +500 |
| 田賦 | 每 16 戶一季 1 金 |
| 稅率 | 輕 ×0.75、中 ×1、重 ×1.3；民心 +12／0／−18 |
| 春天成長 | 人口 × 20% ×（1 − 人口／上限）× 民心／60；超過上限就減掉多出來的四分之一 |
| 招兵、補員 | 一個兵扣一戶；城裡不到 600 戶就招不了；在自己地界解散就還回來 |
| 秋收 | 人口／25 ×（1 + 0.25 × 農田）＋糧田 60／120；被圍的城沒有；剛攻下四季內、鬧盜賊都減 |
| 吃糧 | 一隊滿編一季 8 糧，照人數算；將軍隊每 10 人 1 糧；小國不算 |
| 糧倉上限 | 300 ＋每城 100 ＋糧倉每級 150；多的自動賣掉，2 糧 1 金 |
| 缺糧 | 自動買，2 金 1 糧；買不起就跟欠餉一樣逃兵一成，民心 −20 |
| 開局存糧 | 500 |
| 市 | 每級：人口／120 金＋每條通往別國而且沒在打仗的路 5 金 |
| 冶鐵坊 | 全國招募、補員、維護費 −5／10／15%，只算最高的一座 |
| 馬廄 | 全國車騎的招募、補員、維護費再 −10／20%，只算最高的一座；國內要有開發過的馬場 |
| 官署 | 民心 +6／12／18；貪耗少三分之一／三分之二／全免 |
| 糧倉 | 圍城多撐 1／2 季 |
| 資源地 | 鹽 +30／60 金；鐵 +15／30 金，城裡才蓋得了三級冶鐵坊；馬 +10／20 金；木 +10／20 金，全國建設便宜 5／10%（最多 20%）；糧見秋收 |
| 貪耗 | 超過 6 城，每多一座全國收入 −2%，最多 −30% |
| 民心目標 | 60；都城 +5；稅率；官署；駐軍 +10；新附之地 −30，每季回 2；八季內每多攻下一座新附之地 −10；人口過多最多 −20；被圍 −10；欠餉 −10；缺糧 −20 |
| 民心每季 | 往目標走四分之一，至少 1、最多 6 |
| 民心對收入 | ×（0.7 + 民心／200） |
| 盜賊 | 民心低於 30：收入和秋收 ×0.6，人口每季 −1% |
| 叛變 | 民心低於 10、沒有駐軍、沒被圍、不是本國的都城也不是最後一城：回歸前 350 年的原主（亡了就復國）；本來就是自己的城，變成「叛民」 |
| 攻下城 | 人口剩九成，民心 30（收復自己的故土 50），各建設降一級 |
| 花費（金）／工期（季） | 農田、兵營、官署 200／400／700、1／2／3；冶鐵坊、市 250／500／800、1／2／3；馬廄 300／600、2／3；城牆 150／350／600、1／2／3；糧倉 150／350、1／2；資源地 150／300、1／2 |
| 格數 | 都城 5、一般城 3。城牆、糧倉、資源地不佔格 |

## Review Focus

1. 第一階段的存檔讀進來：人口、民心、糧、資源地要有合理的值，城裡已有的建設不能超過格數，接著玩不出錯。
2. 叛變發生在玩家身上：玩家只剩一城、玩家的城回歸敵國、已亡的國復國，都不能出錯或卡住輪流。
3. 錢和糧同時不夠：只逃一次兵，不能連扣，也不能出現負的金或糧。
4. 排隊的東西後來蓋不了（城丟了、格子滿了、馬場沒了、錢不夠）：不能卡住後面的，也不能白扣錢。
5. 收支明細加總等於國庫實際變動，包括賣糧、買糧、欠餉的那一季。

---

### Task 1：建設表、格子、排隊、拆除

**Files:** Create `Assets/Scripts/Core/Campaign/Works.cs`；Modify `World.cs`（`Town.Level`）、`World.Orders.cs`、`World.Season.cs`、`Atlas.cs`（`Sites`）；Test `Tests/Core.Tests/WorksTests.cs`

**Interfaces — Produces:**
```csharp
public enum Yield : byte { None, Grain, Iron, Salt, Horse, Wood }
public sealed class Work { public int Kind; public string Name, Sign, Gives; public bool Slot; public (int Gold, int Seasons)[] Steps; }
public static class Works { public static readonly Work[] All; public static Work Of(int kind); }
// World：Farm=1 Camp=2 Wall=3 Smith=4 Market=5 Stable=6 Office=7 Granary=8 Site=9 Kinds=10
// Town：int[] Level；List<int> Queue；Farm、Camp、Wall 是 Level 的屬性
// Atlas.Sites：Dictionary<int, (Yield Kind, double X, double Z)>，鍵是城的 Id，一城最多一處
public static int Slots(Town t); public int Filled(Town t);           // 佔格的建設，含正在蓋和排隊的
public string Bars(Town t, int kind);                                 // 這一種能不能再往上蓋，null 是可以（不看錢）
public (int Gold, int Seasons) PriceOf(Town t, int kind);             // 下一級的實際價錢（算上排隊中的級數和林場）
public string Build(int town, int kind); public string Cancel(int town, int kind); public string Raze(int town, int kind);
public int MostStores(Town t);                                        // 圍城撐得住幾季：城牆＋糧倉
```

- [ ] 測試：每種花費和工期照表；一般城第四種佔格的建設被拒、都城第六種被拒，城牆和糧倉照蓋；沒有馬場不能蓋馬廄；沒有鐵不能蓋三級冶鐵坊；沒有資源地的城不能蓋資源地；忙的時候再下令是排隊，不扣錢，前一個蓋好的那一季接著開工並扣錢；錢不夠就等，等到有錢；同一種可以連排兩級；取消排隊不花錢，取消這一季才開工的全額退、之前開工的退一半；拆除不退費、騰出格子；城被攻下時每種各降一級、排隊清空；33 處資源地都在自己那座城的地界、走得到、離城 25 到 58 公里。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 2：人口、稅、收入明細

**Files:** Create `World.People.cs`；Modify `World.cs`、`World.Orders.cs`（招募、解散）、`World.Season.cs`；Test `PeopleTests.cs`；改 `WorldTests.cs`、`OrdersTests.cs` 裡因為農田不再加金而變的數字

**Interfaces — Produces:**
```csharp
// Town：int People, Mood；Realm：int Grain, Tax（0 輕 1 中 2 重）, bool Hungry
public int MostPeople(Town t);
public List<(string What, int Gold)> Earn(Town t);        // 每一項怎麼來的，加總就是 IncomeOf(t)
public string SetTax(string realm, int tax);
public int HireCost(string realm, string type); public int KeepOf(string realm, Troop t);
public int Routes(Town t);                                // 通往別國而且沒在打仗的路有幾條（關津穿過去算到下一座城）
```

- [ ] 測試：開局收入和第一階段一樣（秦 610、燕 490、小國 60）；`Earn` 加總等於 `IncomeOf`，在輕稅、重稅、被圍、剛攻下、鬧盜賊、十城以上時都成立；市的收入在開戰後變少；冶鐵坊只算最高的一座；春天才長人口、超過上限會掉回來、農田提高上限；招 80 人的戟兵扣 80 戶，低於 600 戶被拒，解散還回來；攻下的城人口剩九成。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 3：糧、四季、收支明細

**Files:** Modify `World.People.cs`、`World.Season.cs`；Test `GrainTests.cs`

**Interfaces — Produces:**
```csharp
public int CropOf(Town t); public int EatOf(string realm); public int Barn(string realm);     // 秋收、每季吃多少、最多存多少
public List<(string What, int Gold, int Grain)> Ledger(string realm);                        // 這一季結算會怎麼變，加總等於實際變動（不含補員和開工）
```

- [ ] 測試：只有秋天入庫一次；圍城撐過秋天多撐一季，但那座城沒有秋收；糧不夠先買、買不起才逃兵，而且和欠餉同時發生只逃一次；存太多自動賣；`Ledger` 加總等於 `EndSeason` 後的變動（平時、秋天、賣糧、買糧、欠餉五種情況）；小國不吃糧。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 4：民心、盜賊、叛變、復國

**Files:** Create `World.Mood.cs`；Modify `World.cs`（`Lords.Rebels`、`Realms` 多一國叛民）；Test `MoodTests.cs`

**Interfaces — Produces:**
```csharp
public const string Rebels = "rebel";                            // Lords，名字「叛民」，平時是亡國狀態
public static bool Native(Town t);                               // 開局就是這一國的城
public List<(string Why, int Points)> Causes(Town t); public int Goal(Town t);
public bool Bandits(Town t);                                     // 民心低於 30
```

- [ ] 測試：`Causes` 每一項照表；每季往目標走四分之一、最少 1、最多 6；兩年內連下五城、不駐軍不減稅會叛變，駐軍或輕稅就不會；重稅加新附之地會叛變；叛變回歸原主、原主亡了就復國並有一支三隊的軍隊和滿編守軍；自己的城叛變變成叛民，和原主交戰，打得回來；都城和最後一城不叛；復國後輪流、存檔、勝負都正常；玩家的城叛變時選取和待打的仗不出錯。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 5：資源地的停產

**Files:** Modify `World.People.cs`、`World.Mood.cs`；Test `WorksTests.cs`

**Interfaces — Produces:** `public bool Halted(Town t)`：資源地旁 25 公里內有敵軍，或城被圍。

- [ ] 測試：敵軍走到鹽場旁邊，收入少了鹽場那一項，走開就恢復；糧田被踩著過秋天就沒有那一份；馬場停產時馬廄不打折；沒開戰的別國軍隊路過不算。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 6：存檔版本 2

**Files:** Modify `SaveFile.cs`；Create `Tests/Core.Tests/save-v1.txt`（用 v2.0.31 的程式玩 30 季寫出來的）；Test `SaveFileTests.cs`

- [ ] 測試：版本 2 寫出再讀入再寫出完全相同，接著玩 10 季也相同；`save-v1.txt` 讀得進來，人口、民心、糧、資源地都有值，接著玩 40 季不出錯；壞掉的欄位（負的人口、民心 101、不存在的建設、太長的排隊）回傳 null 和原因。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 7：電腦國家會治理

**Files:** Modify `Regent.cs`（拆出 `Regent.Court.cs`）、`tools/campaign`；Test `RegentTests.cs`

- 稅：新附之地會掉到 25 以下就輕稅；快付不出維護費、或在打仗而且民心還好就重稅；其他中稅。
- 建設：每座城每一種算「一季值多少金」除以花費，挑最高的蓋；留 150 金（打仗留 300）；最值得的那一樣暫時買不起，就不亂買差很多的。
- 養兵上限把買糧的錢算進去；沒有任務的軍隊優先駐在民心快出事的城。
- [ ] 測試：缺糧時先蓋農田；有鹽場先開鹽場；軍隊大的國家會蓋冶鐵坊；新附之地會蓋官署或減稅；前線城會蓋城牆；有馬場的騎兵國家會蓋馬廄；付不出來時先遣散，不會一季之內又招又遣。
- [ ] `tools/campaign -- play` 多印：各種建設蓋了幾次、當過幾次首選、叛變幾次、復國幾次、無戰事下破產或缺糧幾次。
- [ ] 調到：160 局沒有例外；沒有一國第一超過四成、每國至少拿過第一；每種建設都當過首選；沒有國家在沒打仗時連續四季欠餉或缺糧；叛變平均每局至少一次、不超過十次；一季合計 1 秒內；像人的替身玩家仍有國家能稱霸。數字回寫 plan.md → 提交。

### Task 8：城的面板、國庫、提醒

**Files:** Modify `Hud.Realm.cs`（拆出 `Hud.Town.cs`）、`ZhanguoGame.Realm.cs`、`Resources` 字型

- 上方：金和每季增減、糧和到下次秋收夠不夠、城、軍。點國庫開「國庫」表單：`Ledger` 逐項、稅率三個按鈕、改了會怎樣。
- 城面板：人口／上限、民心和趨勢（指著看 `Causes`）、收入（指著看 `Earn`）、秋收；建設是一格一格的漆牌，牌上一個字（農、兵、冶、市、廄、署、牆、倉、資源地用鐵鹽馬木糧），下面幾條橫線是等級；點牌看說明、升級、拆除；點空格挑要蓋什麼；排隊列在下面，可以取消。
- 結束這一季前多提醒：民心低於 25 而且還在掉的城、糧撐不到秋收、有空格又有錢的城。
- 換季消息：秋收多少、哪裡鬧盜賊、哪裡叛變、誰復國。
- [ ] Unity 端編譯檢查通過、字型檢查通過 → 提交。

### Task 9：地圖上看得到資源地和四季

**Files:** Modify `RealmProps.cs`、`RealmView.cs`、`Realm.cginc`、`RealmLand.shader`、`RealmTree.shader`；Test `RealmArtTests.cs`

- 33 處資源地各有暫用模型（冶爐、鹽池、馬欄、伐木場、糧田），沒開發的只有一點痕跡；拉近時有小牌寫一個字，停產是紅邊。
- 春嫩綠、夏深綠、秋黃、冬枯黃而且北方和高處有積雪；換季時慢慢變。
- 城的大小看人口分三級，城外多一圈屋舍。
- [ ] 測試：資源地不在水裡、不在陡坡；五種模型不穿地、面數各在 3,000 以內。
- [ ] 著色器語法檢查 → 提交；`models.md` 補上資源地模型。

### Task 10：自動檢查、文件、發佈

- [ ] `SelfCheck` 加：開國庫表單截圖、開城面板選一格蓋東西、冬天和秋天各一張；`release.yml` 的截圖張數跟著改。
- [ ] 取回 `preview.yml` 打包看畫面，修到好，再刪掉。
- [ ] README、plan.md 補規則和量到的數字。
- [ ] 整個分支由新的 reviewer 看一次，修完。
- [ ] 四份測試全過 → 推 `main` → 確認那一版真的發佈。
