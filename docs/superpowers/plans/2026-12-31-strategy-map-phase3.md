# 戰略大地圖第三階段：武將與後勤 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 誰帶兵、誰守城有差別：武將有能力、特性、功勞和忠誠，會升級、出走、戰死、被俘。軍隊離家越遠越難養：有補給和糧道，冬天走得慢。

**做法：** 規則全部放在 `Core/Campaign`，玩家和電腦用同樣的命令。軍隊和城直接指到那個人（`Host.Hero`、`Town.Keeper`），人不記自己在哪，要查就掃一遍，才不會兩邊對不起來。能力在戰場上先用現有的入口表現（親衛人數、上場人數），戰鬥規則不動。

**技術：** C# 9、NUnit（net8.0）、Unity UI Toolkit。

**規格：** `docs/strategy-map/plan.md` 的 4.3（補給）、4.5、4.7（冬天）、4.8、第 6 節第三階段；戰場那邊的需求在 `docs/strategy-map/battle-needs.md`。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則先寫測試再實作。推之前四份測試全過；改過介面文字要重跑 `python3 tools/build_text.py`。
- 戰鬥規則和士兵模型不動。只推 `claude/strategy-map`；整階段做完、檢查都過了才推 `main`。
- 不多給電腦錢，不讓電腦偷看。一個電腦國家一季 0.1 秒內想完。
- 要讀得到前兩階段的存檔（版本 1、2）。
- 只做這一階段：不做出使、外交態度、變法、家族、裝備、計謀、人物立繪。
- 類別叫 `Hero`，因為戰場那邊已經有 `Officers`（部隊長）。

### 數值（起始值，要用電腦互打調；調過的回寫 plan.md）

| 項目 | 數值 |
|---|---|
| 能力 | 統、勇、智、政，0 到 100；無名的裨將四項都是 30 |
| 統 | 戰力 ×（1 +（統 − 30）× 0.0005）。戰場上還沒有統率的效果，先用多帶幾名親衛代替，等戰鬥那邊做好再換 |
| 勇 | 親衛滿編 29 + 勇÷10 人（裨將 32，和現在一樣；90 是 38） |
| 智 | 每季多走（智 − 30）÷5 公里；補給少耗（智 − 30）÷200 |
| 政 | 守城時那座城收入多 政÷1000（80 是 8%）、民心多 政÷20 |
| 俸祿 | 一人一季 14 金，被關的不領 |
| 功勞 | 打贏 30 ＋ 對方軍力（金）÷20，最多 130；打輸 10；攻下城再加 40；守城每季 5 |
| 升級 | 累計 100、300、600、1,000、1,500，最多五級，每級挑一項能力 +5 |
| 特性 | 善守（被攻打時戰力 +2%）、急攻（主動攻打時 +2%）、善謀（野戰 +2%）、恤卒（勝 5 成、敗 2 成半歸隊，本來是 3 成、1 成）、疾行（每季多走 15 公里）、善攻城（城牆多出來的戰力只算七成）、節糧（補給少耗三分之一）、勸農（秋收 +20%）、理財（收入 +10%）、營造（那座城建設便宜 20%）、得民（民心 +8） |
| 上任 | 在同一個地方馬上生效，不然下一季到；人平時在都城 |
| 忠誠 | 目標 60；本國人 +15；有差事 +10，閒了四季以上 −15；每級 +3；賞賜 +20，每季退 2；欠餉 −25；剛歸順 −25，每季退 2；國家只剩兩座城以下 −15。每季往目標走最多 4 |
| 出走 | 每年春天，忠誠低於 30 的有四成機會走，去本國或別的大國 |
| 賞賜 | 100 金 |
| 來投 | 每年春天每個大國有 1 到 2 人，隔年換一批；費用 40 ＋ 每項超過 40 的部分 ×2 |
| 被俘 | 打輸、主將沒死、不是收兵的：15%；軍隊沒有退路：一定；城破時的郡守：一半。小國和叛民不抓人 |
| 勸降 | 每人每季一次；機會 70 − 忠誠×0.7 ＋ 關了幾季×5（最多 30）＋ 故國亡了 30，夾在 3 到 90% |
| 贖金 | 100 ＋ 每項超過 40 的部分 ×4，關滿兩季才談 |
| 停戰 | 兩國互相放還俘虜 |
| 老死 | 滿 60 歲起，每年春天（歲數 − 58）×1.5% |
| 補給 | 0 到 100，開局 100。沒被圍的己方城裡補滿；自己地界、糧道通：+50；別人地界、糧道通：−15；糧道斷了：自己地界 −10、別人地界 −30；別人地界冬天再 −10 |
| 糧道 | 只有一條：從最近、沒被圍的己方城來，照最省的路走，繞開敵城，最長 450 公里（照走起來的難度算）。敵軍離這條路 25 公里內就截斷，除非牠旁邊 25 公里內有我方的城或軍隊牽制；不會自己改道 |
| 補給見底 | 不夠這一季耗的：歸零，並且每隊逃掉一成 |
| 上場人數 | 補給 30 以上全員上場，0 時 92%，中間照比例；沒上場的人打完還在；守城的一方不受影響 |
| 冬天 | 每季的行軍 ×0.75 |

## Review Focus

1. 前兩階段的存檔讀進來：帶兵的人要還在帶兵，已經戰死的主將不能復活，不能出現兩個同名的人。
2. 人要去的軍隊或城沒了（打光、被攻下、叛變、亡國），或正好被圍：不能卡在半路，不能身兼兩職，也不能不見。
3. 一個能用的人都沒有：全部由裨將帶，介面、存檔、戰場都不出錯。
4. 補給：軍隊在被圍的城裡、國家只剩被圍的城、軍隊只剩一隊一人時斷糧，都不能出錯或留下空的軍隊。
5. 關著人的國家亡了、被關的人的故國亡了、玩家的人被關著時和對方停戰：人都要有合理的下落。

---

### Task 1：人、名冊、存檔版本 3

**Files:** Create `Assets/Scripts/Core/Campaign/Hero.cs`、`Roster.cs`、`World.Heroes.cs`；Modify `World.cs`（`Host.Hero`、`Town.Keeper`、`Lords.Generals`、`Open`）、`SaveFile.cs`；Create `Tests/Core.Tests/save-v2.txt`（用第二階段的程式玩 40 季寫出來）；Test `HeroTests.cs`、`SaveFileTests.cs`

**Interfaces — Produces:**
```csharp
public enum Trait { None, Hold, Rush, Ruse, Care, Swift, Breach, Thrift, Till, Trade, Build, Heart }
public sealed class Hero
{
    public const int Lead = 0, Valor = 1, Wit = 2, Rule = 3, Plain = 30;
    public string Name, Home, Realm = "";          // Realm 空字串是在野
    public int[] Skill;                             // 四項，用上面的編號查
    public Trait Trait; public int Born;            // 哪一季出生，負的
    public int Merit, Level, Spare, Loyal = 70;
    public int Due = -1, ToHost = -1, ToTown = -1;  // 正要去哪、哪一季到
    public string Holder; public int Since, Gift = -99; public bool Turned;   // 被誰關著；從哪一季起關著、閒著或歸順；Turned 是別國歸順過來的
    public string Visit;                            // 今年在哪一國等著被用
}
public static class Traits { public static (string Name, string Gives) Of(Trait t); }
public static class Roster
{
    public sealed class Entry { public string Name, Home, At, Post, Note; public int From, Age; public int[] Skill; public Trait Trait; }   // From：第幾季出現；Post：「軍」「邊」城名或 null
    public static readonly Entry[] All; public static Entry Of(string name); public static bool Fictional(string name);
}
// Host：public Hero Hero; public string General => Hero?.Name; public int Supply = 100;   Town：public Hero Keeper;
// World：public List<Hero> Heroes; public Hero Who(string name); public IEnumerable<Hero> HeroesOf(string realm);   // 不含被關的
public Host HostOf(Hero h); public Town TownOf(Hero h); public int AgeOf(Hero h);
```
名冊的資料：七國與客卿約 55 人，史書有的寫出處，虛構的寫「虛構」。開局 27 人：秦 商鞅（軍）、景監（咸陽）、公孫壯、公子虔；魏 龐涓（軍）、龍賈（邊）、白圭（大梁）、公子卬；韓 孔夜（軍）、申不害（新鄭）、韓明、許息；趙 趙澹（軍，虛構）、趙疵（邊）、大戊午（邯鄲）、公子成；齊 田忌（軍）、鄒忌（臨淄）、田盼（平陰）、孫臏；楚 景舍（軍）、子發（邊）、昭奚恤（郢）、江乙；燕 燕固（軍，虛構）、召和（薊，虛構）、劇成（虛構）。

- [ ] 測試 `HeroTests`：名字不重複、沒有空白、每個 `At` 和 `Post` 都存在、四項都在 1 到 100；開局每國 3 到 4 人，主將和現在一樣，邊軍有人帶，都城有人守；`Fictional("趙澹")` 是 true、`Fictional("龐涓")` 是 false；到了某一季，那一季出現的人在野而且不會出現第二次。
- [ ] 測試 `SaveFileTests`：版本 3 寫讀完全相同（含正要上任、被關、有賞賜的人）；`save-v1.txt`、`save-v2.txt` 讀得進來，帶兵的名字不變、戰死的主將不在名單、再玩 40 季不出錯；同名兩人、一人兩職、指到不存在的軍隊都回傳 null 和原因；亂改一個字 300 次不當掉。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 2：能力和特性帶進戰鬥與行軍

**Files:** Modify `World.cs`、`World.Orders.cs`（`SideOf`、`Settle`）、`World.Season.cs`（`Refill`、`Rest`）、`Odds.cs`、`Clash.cs`、`Clash.Battle.cs`；Test `HeroTests.cs`、`OddsTests.cs`、`ClashBattleTests.cs`

**Interfaces — Produces:**
```csharp
// Side：public int Lead = 30; public Trait Trait; public double Fit = 1;  public int Up(Troop t);      // 上得了場的人數
public static int GuardMost(Host h);      // 親衛滿編
public double StepsOf(Host h, int season);   // 那一季能走幾點（冬天、智、疾行）
```

- [ ] 測試：七國 1,000 和 1,500 金的預設編制，統 90 勇 90 的主將對裨將，勝算都在 60% 到 70%；統 30 勇 30 的和裨將一模一樣；四種戰鬥特性只在該算的時候算（善守在 `Sides[1]`、急攻在 `Sides[0]`、善謀在 `Wall == 1`、善攻城把 1.8 變成 1.56）；恤卒的歸隊比例；`Fit` 0.92 時 80 人上場 73 人，打完沒上場的 7 人還在；統率和特性在戰場上換成等值的親衛，打完就散；親衛補到自己的滿編，換成勇低的主將就減到他的滿編；智 80 的一季多走 10 公里、疾行再多 15；冬天 75。
- [ ] `tools/campaign -- odds` 加一組：同樣的兵，一邊統 90 勇 90、一邊裨將，真的打 200 場，勝率要在自動結算算的 ±7 個百分點內。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 3：派差事、郡守、俸祿

**Files:** Modify `World.Heroes.cs`、`World.People.cs`（`Tally`、`CropOf`、`Upkeep`、`Reckon`）、`World.Mood.cs`、`World.Works.cs` 或 `World.Orders.cs`（`PriceOf`）；Test `HeroTests.cs`

**Interfaces — Produces:**
```csharp
public string Appoint(Hero h, int host, int town);   // 兩個都 -1 是召回；null 是成功
public int CellOf(Hero h);                            // 人在哪一格
public int Salary(string realm);                      // 已經算進 Upkeep
```

- [ ] 測試：同一座城裡換主將馬上生效，舊的主將閒下來；派到別的城要下一季到，路上兩邊都不算有他；要去的軍隊打光、城丟了，就回來待命；兩個人派去同一個位置，後派的算；被圍的城進不去也出不來；別國的人、被關的人不能派；郡守的政加收入和民心，`Earn`、`Causes` 加總仍然對；勸農、理財、營造、得民各自有效；俸祿在 `Ledger` 有一行，加總仍等於實際變動；沒有駐軍的城由郡守帶守軍。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 4：功勞、升級、戰死、被俘、老死

**Files:** Modify `World.Heroes.cs`、`World.Orders.cs`（`Settle`、`Capture`、`Flee`、`Peace`）、`World.Mood.cs`（叛變）、`World.Season.cs`；Test `HeroTests.cs`、`SiegeTests.cs`

**Interfaces — Produces:**
```csharp
public static int Need(int level); public string Train(Hero h, int skill);
public double Sway(Hero h); public string Persuade(Hero h);        // 勸降的機會；做一次，沒成功回傳「他不肯」
public static int Price(Hero h); public string Ransom(Hero h);     // 贖金；付錢放人
public string Execute(Hero h);
```

- [ ] 測試：功勞和升級照表，每級挑一項、到 100 為止；戰死的人從名單消失；打輸沒死的有時被俘，收兵的不會；沒有退路的一定被俘；小國贏了不抓人；城破時郡守一半被俘、一半回都城；勸降一季只能試一次，成功後歸順、忠誠 45；贖金從一國轉到另一國，錢不夠被拒；停戰互相放還；關著人的國家亡了，人回故國或在野；故國亡了的人在野而且好勸；老死照機率（固定種子）。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 5：忠誠、出走、來投

**Files:** Modify `World.Heroes.cs`、`Roster.cs`（虛構名字產生）；Test `HeroTests.cs`

**Interfaces — Produces:**
```csharp
public List<(string Why, int Points)> Bonds(Hero h); public int Faith(Hero h);   // 忠誠的原因和目標
public string Reward(Hero h); public static int Fee(Hero h); public string Recruit(string realm, Hero h);
public IEnumerable<Hero> Guests(string realm);
```

- [ ] 測試：`Bonds` 每一項照表、加總等於 `Faith`；每季最多走 4；忠誠低於 30 的春天會走，走了就到別國，原來的位置空出來；賞賜扣 100 金、慢慢退；每年春天每個大國 1 到 2 人來投，隔年換人，本國人優先；錢不夠不能用；名冊用完就產生虛構的人，名字不和任何人重複；三十年下來（固定種子）每個活著的大國都還有 3 人以上可用。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 6：補給、糧道、冬天

**Files:** Create `Assets/Scripts/Core/Campaign/World.Supply.cs`；Modify `World.Season.cs`；Test `SupplyTests.cs`

**Interfaces — Produces:**
```csharp
public Town Source(Host h);          // 糧從哪座城來，斷了是 null
public (Town From, List<int> Path, Host Cut) Line(Host h);   // 糧從哪座城來、經過哪些格子、被誰截斷
public int Ration(Host h);           // 這一季補給會加減多少（智和節糧已經算進去）
```

- [ ] 測試：己方城裡一季補滿；自己地界 +50；敵境糧道通 −15、冬天 −25；敵軍站到路中間，糧道就斷、變成 −30，走開又通；450 公里外沒有糧道；繞過沒攻下的敵城，糧道不通；被圍在城裡的不變；見底那一季逃一成，再下一季再逃；只剩一人的隊伍逃光就沒有這一隊；智 90 少耗三成、節糧少耗三分之一；糧道斷了的軍隊在敵境待四季後，對同樣編制的勝算低於 25%；糧道通的待四季還沒有影響。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 7：電腦會用人、會顧糧道

**Files:** Create `Assets/Scripts/Core/Campaign/Regent.Heroes.cs`；Modify `Regent.cs`（`Act`、`Invade`、`Weary`）、`Regent.Court.cs`、`tools/campaign`；Test `RegentTests.cs`

- 用人：最能打的帶最大的軍隊，最會治理的守都城，再來是快叛變的城和收入高的城；錢夠就用來投的人；升級挑自己差事用得到的；忠誠低於 40 又有錢就賞；關著的人每季勸降，自己的人被關就付贖金。
- 補給：走過去加圍城要耗的超過手上的就不去；圍到快斷糧，打得下就強攻，打不下就退；補給不到 60 不出門。
- [ ] 測試：主將戰死後兩季內換人；都城有郡守；補給快完的圍城軍會退或強攻，不會餓死在城下；沒有糧道的遠征不去；有錢時會用來投的人；升級的點數不會一直放著。
- [ ] `tools/campaign -- play` 多印：每國平均幾人、戰死、被俘、勸降、贖回、出走、老死各幾次、斷糧逃兵幾次、軍隊在敵境平均待幾季。
- [ ] 量 160 局：沒有例外；沒有一國第一超過四成、每國至少拿過第一；一季合計 1 秒內；來回晃不超過 6 季；叛變平均每局 1 到 10 次；斷糧逃兵每局有但不到軍隊季數的一成。像人的替身玩家七國各 8 局。數字回寫 plan.md → 提交。

### Task 8：介面

**Files:** Create `Assets/Scripts/Game/Hud.Heroes.cs`；Modify `Hud.Realm.cs`、`Hud.Town.cs`、`ZhanguoGame.Realm.cs`、字型

- 上方多一個「武將」鈕。表單左邊是名單（在職、來投、被關在別國、關在我國），一行有名字、四項能力、差事、忠誠；點了右邊出現那個人：出處一句話、特性、忠誠的原因、功勞，和能做的事（派去哪支軍隊或哪座城、召回、賞賜、升級、錄用、勸降、要贖金、處死、贖回）。
- 軍隊面板：主將的四項和特性、「換主將」；補給用一條橫條，寫這一季會加減多少、糧從哪座城來；斷了用警告色。
- 城面板：郡守一行，寫他讓收入、民心多多少，「換人」。
- 交戰表單：兩邊主將的統和勇；有人沒上場就寫幾人；勝算那一行寫主將和特性讓戰力差多少。
- 換季提醒：可以升級的人、閒著的人、有人來投、忠誠低於 40、補給不到 30 的軍隊、有人被關著。
- [ ] Unity 端編譯檢查通過、字型檢查通過 → 提交。

### Task 9：地圖上看得到糧道

**Files:** Modify `ZhanguoGame.Realm.cs`（`Marks`、`Split`）、`Hud.Realm.cs`

- 選到在外面的軍隊時（自己的、正在交戰的敵國的），畫一條從糧源到軍隊的細點線，被截斷就變紅；軍旗旁的人數牌，補給不到 30 時加一個紅色的「糧」字。
- 路線預覽和「要走幾季」照冬天、智、疾行算。
- [ ] 測試：`StepsOf` 用在預覽，和實際走的一樣（`MarchingTests` 比對一條跨過冬天的路）→ 提交。

### Task 10：自動檢查、文件、發佈

- [ ] `SelfCheck` 加：武將表單、換主將、軍隊面板有補給、交戰表單有主將能力各一張；`release.yml` 的截圖張數跟著改。
- [ ] 取回 `preview.yml` 打包看畫面，修到好，再刪掉。
- [ ] README、plan.md 補規則和量到的數字；`battle-needs.md` 寫清楚現在哪些已經從地圖這邊給、哪些還等戰場做。
- [ ] 整個分支由新的 reviewer 看一次，修完。
- [ ] 四份測試全過 → 推 `main` → 確認那一版真的發佈。
