# 戰略大地圖第四階段：合縱連橫與變法 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 各國之間有交情、有信用、有條約，提議時像秤東西一樣看得到對方差多少才肯答應。一國獨大時，別國會合縱抵抗；獨大的那國可以用連橫拆散他們。每年可以推一條變法。

**做法：** 規則放在 `Core/Campaign`，玩家和電腦用同樣的命令。態度比照民心和忠誠：一項一項列得出來的「目標」，每季慢慢走過去，遇到大事當場跳一下。提議只有一種東西 `Deal`：雙方約定的、我給的、我要的；`Regent.Weigh` 把每一項換成金來秤，介面和電腦看的是同一把秤。合縱同一時間最多一個，對象是「獨大」的那一國。

**技術：** C# 9、NUnit（net8.0）、Unity UI Toolkit。

**規格：** `docs/strategy-map/plan.md` 的 4.2（變法）、4.5（出使）、4.6、4.8、4.9，第 6 節第四階段。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則先寫測試再實作。推之前四份測試全過；改過介面文字要重跑 `python3 tools/build_text.py`。
- 戰鬥規則和士兵模型不動。只推 `claude/strategy-map`；整階段做完、檢查都過了才推 `main`。
- 不多給電腦錢，不讓電腦偷看。一個電腦國家一季 0.1 秒內想完。
- 要讀得到前三階段的存檔（版本 1、2、3）。
- 小國只能宣戰和停戰，不簽別的條約，也不會被邀進合縱。
- 只做這一階段：不做說客計謀、歷史事件、親自攻城。

### 數值（起始值，要用電腦互打調；調過的回寫 plan.md）

| 項目 | 數值 |
|---|---|
| 態度 | −100 到 100，甲怎麼看乙、乙怎麼看甲各一個，開局 0。每季往目標走最多 3 |
| 態度的目標 | 接壤 −10；交戰 −40；佔著我們的故土，一座 −8，最多 −40；獨大 −40；互市 +10；借道 +5；同盟 +25；一起合縱 +20；對方稱臣 +10、向對方稱臣 −10；對方的質子在我國 +10；同時和同一個大國交戰 +15；信用（信用 − 70）÷ 2；天子之怒 −30，每季退 2；對方的使者 智 ÷ 5 |
| 態度當場跳 | 送禮 每 20 金 +1，一季最多 +15；宣戰 −20；攻下一座城 −10；解除條約 −10；背約 −40；停戰 +10；歸還故土 +25 |
| 信用 | 0 到 100，開局 70，每兩季 +1。背約：停戰中動手 −25、毀互市或借道 −10、毀同盟、稱臣或合縱 −40；盟國被打不出兵 −20；單獨退出合縱 −15 |
| 解除條約 | 不扣信用，但四季內不能宣戰 |
| 互市 | 兩國要接壤；每季兩邊各收：較小那一國的城收入 ÷ 20 |
| 借道 | 互相可以走進對方的地界，糧道也能經過 |
| 同盟 | 包含借道。一方被宣戰，另一方兩季內要向對方宣戰 |
| 稱臣 | 每季把城收入的 15% 交給宗主；宗主不能打它，它被打時宗主要出兵。稱霸要的都城，臣服的國家也算 |
| 質子 | 送一位沒有差事的武將去對方那裡。送的一方背約或宣戰，人就變成俘虜；收的一方背約，人就回國；四年後自己回來 |
| 獨大 | 國力（城收入＋兵力值多少金的一半）超過第二名的 1.4 倍，而且有 7 城以上；掉到 1.2 倍以下就不算了 |
| 合縱 | 有獨大的國才能組，至少三國（只剩三國時兩國）。同盟國之間停戰、互相借道、不能開打；其中一國和對象開戰，其他國兩季內要跟進。對象不再獨大滿四季就散，散了以後互不宣戰四季 |
| 連橫 | 獨大的國單獨和一國談：給金、糧或城，換它退出合縱並停戰八季；退出的八季內不能再加入 |
| 周天子 | 第一個攻下洛陽的大國得 600 金，握著洛陽時全國民心 +5；其他大國的態度當場 −25，還有「天子之怒」 |
| 變法 | 一次一條，要四季；花費 400 ＋ 已經做過的條數 × 150；施行的那一年全國民心 −5。開局：秦 什伍編戶、魏 盡地力、楚 郡縣、齊 平糴、韓 循名責實、趙 材官選練、燕沒有 |

變法 12 條：

| 編號 | 名稱 | 好處 | 代價 |
|---|---|---|---|
| 1 農 | 盡地力 | 秋收多兩成 | 民心 −3 |
| 2 農 | 平糴 | 買糧賣糧都是一金一糧（本來 2 金買 1 糧、2 糧賣 1 金），倉庫多放一半 | 每座城每季 2 金 |
| 3 農 | 廢井田 | 田賦多一成二 | 武將忠誠 −6 |
| 4 農 | 重農抑商 | 人口長得快三成，一級農田多住 750 戶（本來 500），農田便宜四分之一 | 市的收入少一成半 |
| 5 兵 | 軍功爵 | 戰力多 3%，帶兵的功勞多一半 | 養兵貴 5% |
| 6 兵 | 什伍編戶 | 補員快一半 | 民心 −4 |
| 7 兵 | 材官選練 | 多帶一支軍隊；特色兵招募便宜四分之一，一級兵營就招得到 | 養兵貴 3% |
| 8 兵 | 胡服騎射 | 車騎招募和維護便宜兩成，全軍一季多走 5 公里 | 民心 −3 |
| 9 法 | 連坐 | 不會鬧盜賊，民心低於 12 才叛變 | 民心 −5 |
| 10 法 | 郡縣 | 貪耗減半，新攻下的城兩季後就正常收稅 | 沒有郡守的城收入少 6% |
| 11 法 | 循名責實 | 郡守的收入和民心效果加倍 | 每人俸祿多 6 金 |
| 12 法 | 廢世祿 | 俸祿減半，建設便宜一成 | 武將忠誠 −8 |

### 秤（`Regent.Weigh`，單位是金，正的是好處）

- 金：收 N 是 +N，給是 −N，給超過國庫一半的部分算兩倍；給完剩不到一季維護費的一半就「拿不出來」。
- 糧：收 +0.8、給 −1.5；給完不夠吃到秋收的部分算三倍。
- 城：值 `Prize(t)` ＝ 一季收入 × 20 ＋ 建設花掉的一半 ＋ 自己的故土再加三成。收算八成，給算 1.6 倍。
- 停戰：想停（`WantsPeace`）時是正的：200 ＋（1 − 我軍力 ÷ 對方軍力）× 收入 × 6，被圍的城每座再加 `Prize` 的一半；不想停時是負的：勝算越大越不肯。
- 互市、借道、同盟、收質子：看態度，見 Task 3 的公式；只會抵掉自己的壞處，不會為了它付錢。
- 向 X 宣戰：看 X 有多強、本來想不想打它。退出合縱：看怕不怕那一國。
- 對方信用低於 70，每一條條約再扣（70 − 信用）× 6。對方有使者在我國，總分加 智 × 2。
- 加起來不小於 0 就答應；介面寫「願意」或「還差 N 金」。

## Review Focus

1. 前三階段的存檔讀進來：正在打的仗、停戰、提議停戰的國家都還在，再玩 40 季不出錯。
2. 條約的一方亡了、復國了，或整個合縱只剩一國：條約、質子、使者、宗主都要有合理的下落，不能指到不存在的國家。
3. 割讓的城裡有軍隊、郡守、正在蓋的東西、路過的軍隊，或下一季剛好被圍：不能卡住，也不能送掉最後一座城和都城。
4. 提議送出去到答覆之間情況變了（錢花掉了、城丟了、已經停戰了）：說得出為什麼不成立，不能扣成負的。
5. 玩家反覆簽約、解約、賣城、買城、送禮：不能無中生有賺錢，也不能把態度刷到頂。

---

### Task 1：態度、信用、條約，存檔版本 4

**Files:** Create `Assets/Scripts/Core/Campaign/World.Courts.cs`；Modify `World.cs`（`Pact`、`Realm`、`Passable`）、`World.Orders.cs`（`Declare`、`Peace`）、`World.Season.cs`（`Rest` 不用改，`EndSeason` 加一步）、`World.People.cs`（互市、納貢進帳）、`SaveFile.cs`；Create `Tests/Core.Tests/save-v3.txt`（用第三階段的程式玩 40 季寫出來）；Test `CourtTests.cs`、`SaveFileTests.cs`

**Interfaces — Produces:**
```csharp
public enum Treaty { Trade, Pass, Ally }                       // 互市、借道、同盟
// Pact：public int[] Mind = { 0, 0 };  public bool[] Signed = new bool[3];  public int Made = -99;  public string Vassal;     Mind[0] 是 A 怎麼看 B
// Realm：public int Trust = 70;
public Pact Tie(string a, string b);                            // 沒有就建一個
public int Regard(string a, string b);                          // a 怎麼看 b
public List<(string Why, int Points)> Motives(string a, string b);  public int Leaning(string a, string b);   // 目標
public void Nudge(string a, string b, int by);                  // 當場跳
public bool Bound(string a, string b, Treaty t);
public bool Kin(string a, string b);                            // 同盟、主從、一起合縱：不能打
public static bool Border(...)；public bool Borders(string a, string b);
public int TradeOf(string a, string b);  public int Tribute(string vassal);
public string Sign(string a, string b, Treaty t);               // 檢查合不合法再生效，談成的交易用它
public string Revoke(string by, string to, Treaty t);           // 解除，四季內不能宣戰
public string Submit(string vassal, string lord);  public string Free(string by, string other);   // 稱臣、解除主從
public string Declare(string by, string on, bool breach = false);
public string Breaks(string by, string on);                     // 現在宣戰會毀掉哪些約，沒有是 null
```

- [ ] 測試 `CourtTests`：
  - 態度：開局兩國接壤的目標是 −10、不接壤是 0；每一項各一個斷言（交戰 −40、故土一座 −8、互市 +10、同盟 +25、共同的敵人 +15、信用 40 是 −15）；一季走 3 點；夾在 ±100。
  - 互市：秦、魏簽了以後兩國的帳上各多一行「互市」，金額是較小一方城收入 ÷ 20；開戰就停；不接壤簽不了；小國簽不了。
  - 借道：簽了以後 `Passable` 是 true，糧道走得過對方的地界；解除以後，站在對方地界的軍隊三季後送回國。
  - 宣戰：有條約時 `Declare` 說得出有哪些約，不宣戰；`breach` 是 true 才打，信用照表扣，對方的態度 −40；解除條約四季後宣戰不扣信用。
  - 稱臣：每季交 15%，兩邊的帳對得起來；宗主打它算背約；宗主亡了就自由；有宗主的不能再向別人稱臣，有臣的不能稱臣。
  - 亡國、復國：條約、稱臣、質子全部清掉，信用回到 70。
- [ ] 測試 `SaveFileTests`：版本 4 寫讀一樣；`save-v1`、`v2`、`v3` 讀得進來；`offer` 變成停戰的提議；亂改一個字 300 次不當掉。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 2：盟國的義務、使者、質子、周天子

**Files:** Modify `World.Courts.cs`、`World.Heroes.cs`、`Hero.cs`、`World.Orders.cs`（`Capture`）、`World.Mood.cs`；Test `CourtTests.cs`、`HeroTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Call { public string Who, Foe, For; public int Until; }     // Who 要在 Until 以前向 Foe 宣戰，幫 For
// World：public List<Call> Calls; public string Son; public int SonAt;      // 誰先攻下洛陽、哪一季
// Hero：public string Envoy;  public bool Pledge;                             // 出使哪一國；關在那裡是當質子
public string Dispatch(Hero h, string to);                      // 出使。下一季到，開戰就回來
public Hero EnvoyOf(string from, string at);
internal void Lodge(Hero h, string at);                         // 送質子，談成的交易用它
```

- [ ] 測試：盟國被宣戰，另一方收到一筆 `Call`；兩季內宣戰就算數，沒宣戰就同盟作廢、信用 −20、對方態度 −30；和敵人停戰中的不算失約；主動宣戰的一方不能叫盟國幫忙；宗主也一樣。
- [ ] 測試：使者下一季到，智 90 讓態度的目標 +18；開戰就回國待命；一國在一國只有一位使者；他占一份差事（不能又帶兵）；守城一樣每季 5 點功勞。
- [ ] 測試：質子不算本國能用的人、不領俸祿；送的一方宣戰，他變成俘虜（可以勸降、贖回）；收的一方宣戰，他回國；四年後自己回來；收的一方亡了他回國。
- [ ] 測試：先攻下洛陽的得 600 金，其他大國態度 −25；第二次換手什麼都沒有；握著洛陽民心 +5；小國之間不算。
- [ ] `Fits` 和存檔跟著改 → 失敗 → 實作 → 通過 → 提交。

### Task 3：談判：一份交易值不值得

**Files:** Create `Assets/Scripts/Core/Campaign/World.Deals.cs`、`Regent.Scales.cs`；Modify `World.Orders.cs`（`OfferTruce` 改成用它）；Test `DealTests.cs`

**Interfaces — Produces:**
```csharp
public enum Good { Gold, Grain, Town, Truce, Trade, Pass, Ally, Vassal, Hostage, War, Quit }
public sealed class Term { public Good Kind; public int N; public string Who; }     // N 是金額或城的編號，Who 是人名或要打的國
public sealed class Deal { public string From, To; public List<Term> Both, Give, Take; public Deal Turned(); }
// World：public List<Deal> Asks;                              // 電腦向玩家提的，等玩家答
public string Bars(Deal d);                                     // 哪一條不成立，null 是都可以
public string Propose(Deal d);                                  // 對方是電腦當場答；是玩家就排進 Asks
public string Seal(Deal d);                                     // 照單全收
public static List<(string What, int Points)> Regent.Weigh(World w, Deal d, string side);
public static int Regent.Balance(World w, Deal d, string side);
```
態度的公式：互市 `min(0, 每季互市 × 8 + 態度 × 4 − 40)`；借道 `min(0, 態度 × 5 − 100)`，有共同的敵人再 +100；同盟 `min(0, 態度 × 8 − 280 + 共同敵人 150 + 有別國獨大 200 − 對方正在打的每一個大國 80)`；向對方稱臣 `−收入 × 6 − 600`，想停戰而且軍力不到對方三成五時改成 `+收入 × 2`；收對方稱臣 `+貢金 × 10`；送質子 `−(四項能力總和)`，收質子 `+80`；向 X 宣戰 `−(X 軍力 ÷ 我軍力) × 收入 × 3 − X 態度 × 5`；退出合縱 `−400 − 收入 × 1.5 + 態度 × 5`。

- [ ] 測試：
  - 合法：給的比國庫多、給都城、給最後一座城、給被圍的城、給不和對方接壤的城、同一座城給兩次、和自己談、和亡國談、沒開戰談停戰、開戰中談互市（沒有一起談停戰）、質子有差事或不是自己的人——每一種都說得出原因。
  - 成交：金和糧一邊少一邊多；城換主人，郡守和軍隊回自己國，正在蓋的停工，守軍換人；停戰、互市、同盟真的生效；向 X 宣戰真的宣了。
  - 秤：打輸的一方要求停戰是正的，打贏的是負的，補到剛好的金就答應；互市不會讓對方倒貼錢；態度 −50 的不肯結盟，態度 60 的肯；信用 30 的比信用 70 的難談；有使者比較好談；同一座城買進來再賣回去一定虧；拿不出來的錢不會答應。
  - 給玩家的提議排進 `Asks`；答覆時情況變了就說不成立；玩家按結束這一季就清掉。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 4：獨大、合縱、連橫

**Files:** Create `Assets/Scripts/Core/Campaign/World.League.cs`；Modify `World.Season.cs`（`EndSeason`、`Rules`、`Giant`）、`World.Deals.cs`（`Quit`）；Test `LeagueTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class League { public string Target; public List<string> Members; public int Since, Calm; }
// World：public string Feared; public League Union; public Dictionary<string,int> Left;   // 誰哪一季以前不能再加入
public string Rally(string by);                                 // 號召合縱：問每一國，夠三國就成立
public bool Willing(string realm);                              // 這一國現在肯不肯加入（電腦）
public string JoinUnion(string realm);  public void Quit(string realm);
public double Lead();                                           // 第一名是第二名的幾倍
```

- [ ] 測試：國力 1.4 倍、7 城以上才算獨大，掉到 1.2 倍以下才不算；沒有獨大的國不能合縱；成立時同盟國之間的仗停掉，不能互相宣戰，可以互相借道；一國和對象開戰，其他國收到 `Call`；電腦盟國兩季內真的宣戰；退出的八季內不能再加入、信用 −15；只剩一國就散；對象不再獨大四季就散，散了以後四季內互不宣戰；對象亡了就散；玩家可以號召、可以拒絕。
- [ ] 稱霸：臣服的國家的都城算數。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 5：變法

**Files:** Create `Assets/Scripts/Core/Campaign/Laws.cs`、`World.Laws.cs`；Modify `World.People.cs`、`World.Mood.cs`、`World.Works.cs`、`World.Orders.cs`（`Trains`）、`World.Season.cs`（`Refill`）、`World.Heroes.cs`、`Odds.cs`；Test `LawTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Law { public int Id; public string Branch, Name, Gives, Costs, Note; }     // Note 是出處
public static class Laws { public const int Till = 1, Level = 2, Fields = 3, Plough = 4, Ranks = 5, Rolls = 6, Picked = 7, Riders = 8, Bail = 9, Counties = 10, Audit = 11, Merit = 12; public static readonly Law[] All; public static Law Of(int id); }
// Realm：public int Done;（位元）public int Law, LawDue;
public bool Has(string realm, int law);  public int LawCost(string realm);  public string Enact(string realm, int law);
```

- [ ] 測試：12 條各一個，寫出沒有和有的數字（收入、維護、秋收、民心、招募價、忠誠……）；說明裡的數字和做的一樣；一次一條、四季後生效、施行中民心 −5、錢不夠不能、做過的不能再做；亡國再復國從頭來；開局各國做過的對。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 6：電腦會談、會盟、會變法

**Files:** Create `Assets/Scripts/Core/Campaign/Regent.Envoys.cs`；Modify `Regent.Court.cs`（`WantsPeace`、`Pounce`、`Court`）、`Regent.Heroes.cs`、`tools/campaign/Program.cs`；Test `RegentTests.cs`

- 每季每國最多主動談成一件，照這個順序看：求和（先空手，不夠就補金，最多國庫一半，再不夠就割一座接壤的城或稱臣）→ 有獨大的國就合縱 → 自己獨大就連橫（挑最便宜的一國，最多花國庫六成）→ 互市 → 同盟（最多兩國）→ 想打的國家有約就先解除。
- 不背約；簽了八季內不解除。盟國叫就去，除非軍力不到敵人三成。
- 宣戰的目標不選 `Kin`、停戰中的；合縱時優先打對象。洛陽還沒有人打過時，國力不是第一的不去打周。
- 使者：有多的人又有想拉攏的國就派智最高的。變法：把每一條套上去算收入、維護、民心的差，除以花費，最划算的先做，手上留 300 金。
- [ ] 測試：打輸的會求和、拿得出錢就給；有人獨大時會組成合縱並跟著開戰；獨大的會收買一國；八季內不解約、從不背約（讓七國自己玩 120 季，逐季檢查）；不打盟國；盟國被打會出兵；每一條變法都在某種局面下是首選。
- [ ] `tools/campaign -- play` 多印：每局簽了幾件互市、同盟、停戰（有沒有付錢）、割了幾座城、獨大的季數、合縱幾次、撐幾季、連橫成功幾次、每國做幾條變法、每條各做幾次。
- [ ] 量 160 局：第三階段的標準照舊；獨大超過四季的局八成以上遇到合縱；合縱成立時和十二季後比，第一名對第二名的倍數平均要變小；背約 0 次。替身玩家七國各 8 局。數字回寫 plan.md → 提交。

### Task 7：介面：外交

**Files:** Create `Assets/Scripts/Game/Hud.Courts.cs`；Modify `Hud.Realm.cs`（`ShowRealms`、`Relation`、`SeasonNews`、`AskWar`）、`Hud.Town.cs`（提醒、國庫）、`Hud.Heroes.cs`（出使、質子）、字型

- 「列國」換成「外交」：左邊名單（國名、城數、國力、他們對我的態度、條約），右邊是那一國的詳細：態度一項一項、信用、條約和「解除」、使者、「談判」「宣戰」。上面一行是合縱的狀況和「號召合縱」「加入」。
- 宣戰有約在身時，表單寫清楚會毀掉哪些約、信用掉多少。
- 換季提議一件一件問，寫出每一條；城的面板「關係」改成態度的數字。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 8：介面：談判的秤

**Files:** Create `Assets/Scripts/Game/Hud.Deals.cs`；字型

- 三欄：我們給、雙方約定、他們給。金和糧用加減鈕（50 一格），城和人從清單挑，條約是開關；不成立的灰掉，指著看原因。
- 底下一條秤：對方在意的每一項和分數，最後是「願意」或「還差 N 金」；「補到剛好」一鍵加金。送出去對方當場答。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 9：介面：變法

**Files:** Create `Assets/Scripts/Game/Hud.Laws.cs`；Modify `Hud.Realm.cs`、`Hud.Town.cs`（提醒）、字型

- 上方多一個「變法」鈕：農、兵、法三欄各四條，寫好處、代價、出處；做過的打勾，正在做的寫還要幾季，能做的有按鈕和價錢。
- 國庫的帳看得到互市、貢金、變法讓各項差多少。提醒：錢夠又沒有在變法。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 10：自動檢查、文件、發佈

- [ ] `SelfCheck` 加：外交、談判、變法、有國家提議各一張，並真的談成一件；`release.yml` 的張數跟著改。
- [ ] 取回 `preview.yml` 打包看畫面，修到好，再刪掉。
- [ ] README、plan.md 補規則和量到的數字。
- [ ] 整個分支由新的 reviewer 看一次，修完。
- [ ] 四份測試全過 → 推 `main` → 確認那一版真的發佈。
