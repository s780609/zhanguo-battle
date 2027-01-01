# 戰略大地圖第六階段之一：史事、結局、新手引導 施工計畫

> 給執行的人：用 superpowers:executing-plans 一項一項做，步驟用 `- [ ]` 勾。

**目標：** 史書上那三十年的大事會在這一局裡找上門，由遇到的國家自己決定；馬陵之戰可以從大地圖打進現有的關卡，結果帶回大地圖。一局結束有像樣的結局：每國的興衰、大事年表、和真正的歷史對照。第一次玩的人有一步一步的引導。

**做法：** 一件事是一筆資料 `Tale`：什麼時候、哪一國、要什麼條件、經過、出處、二到三個選項。選項的結果由 `Deed` 組成，同一筆 `Deed` 既負責執行，也負責說明文字，還負責讓電腦估價，三邊不會不一致。`World` 逐年記下各國城數和大事，結局畫面只讀這些。引導的每一步「做到了沒」寫在 Core，可以測。

**技術：** C# 9、NUnit（net8.0）、Unity UI Toolkit。

**規格：** `docs/strategy-map/plan.md` 第 6 節第六階段。說客計謀和畫面打磨在 6b，第二個開局年份和七國平衡在 6c，這一份不做。

## Global Constraints

- 平台 Windows PC；`Core`、`Art` 不能用 UnityEngine；`tools`、`Tests` 是 net8.0，警告當錯誤。Game 用不到 Core 的 internal。
- 註解、文件、commit 訊息用繁體中文，不提個人資料和模型代號。
- 規則先寫測試再實作。推之前四份測試全過；改過介面文字要重跑 `python3 tools/build_text.py`。
- 戰鬥規則、`Scenario.Maling` 和士兵模型不動。只推 `claude/strategy-map`；整階段做完、檢查都過了才推 `main`。
- 不多給電腦錢，不讓電腦偷看。電腦和玩家遇到同樣的事、同樣的選項。
- 要讀得到版本 1 到 4 的存檔。
- 史事都要寫得出出處；沒有出處的（天災）不寫「史書」。引文照原文的意思用白話寫，不編造原文。

### 數值（起始值，要用電腦互打調；調過的回寫 plan.md）

金和糧跟著國家的大小走：金的單位是「全國戶數 ÷ 16」，就是中稅時一季的田賦，記成「賦」；糧的單位是「一次秋收」，記成「收」。介面寫的是換算好的數字，湊成十的倍數。

| 項目 | 數值 |
|---|---|
| 一國多久遇到一件 | 兩件之間至少隔 3 季。史事：在它的年份裡，條件成立後平均分散到剩下的每一季。天災人事：每季 12% |
| 選項 | 付不起的不能選；一定有一個不用付的 |
| 沒有回答就結束這一季 | 朝臣代為決定，用電腦的那把尺 |
| 電腦 | 每個選項的結果折成金加起來，史書上那樣做的加 60 |
| 馬陵伏擊成功的機會 | 50% ＋（孫臏的智 − 龐涓的智）%，夾在 30% 到 90% |
| 馬陵伏擊成功 | 龐涓戰死，他的軍隊損失七成、退回最近的城；太子申在魏就被俘；兩國開戰；向齊求救的那國態度 +25 |
| 馬陵伏擊失敗 | 齊國帶兵的那一位（田忌優先）的軍隊損失四成 |
| 親自打馬陵 | 打贏而且龐涓死了，和伏擊成功一樣；打贏但龐涓逃了，魏軍損失五成；打輸，和伏擊失敗一樣，主將戰死就真的戰死 |

史事 21 件，加上魏國那一邊的馬陵（chase）：

| 編號 | 事 | 哪一國 | 前幾年 | 條件 | 選項（◎ 是史書上的做法） |
|---|---|---|---|---|---|
| mirror | 門庭若市 | 齊 | 349–342 | 鄒忌在齊 | ◎懸賞求諫：金 −.25 賦、民心 +6、燕趙韓魏的態度 +6 ／ 誇兩句就算了：鄒忌忠誠 −15 |
| fox | 狐假虎威 | 楚 | 349–342 | 昭奚恤、江乙在楚 | 防著昭奚恤：昭奚恤 −25、江乙 +20 ／ 照樣信他：昭奚恤 +20、江乙 −25（史書沒寫楚王怎麼答） |
| merit | 子發辭賞 | 楚 | 349–338 | 子發在楚，功勞 40 以上 | ◎成全他：子發 +10、其他人 −4 ／ 有功就要賞：金 −.2 賦、全體 +6 |
| clerk | 論功按序 | 韓 | 349–338 | 申不害在韓 | ◎不給他堂兄官：申不害 −5、民心 +4 ／ 給他面子：申不害 +20、其他人 −5 |
| crown | 典冠加衣 | 韓 | 347–336 | — | ◎典衣、典冠一起罰：全體 −4、金 +.3 賦（人人守自己的職分） ／ 賞典冠：全體 +4、金 −.1 賦 |
| fengze | 逢澤之會 | 魏 | 344–342 | 魏有 6 城 | ◎穿王服會諸侯：金 +.6 賦、民心 +4，齊楚 −20、韓趙燕 −8、秦 +10 ／ 看穿了不上當：齊楚 +8 |
| maling | 馬陵 | 齊 | 343–338 | 龐涓帶兵在外、魏和某大國交戰、孫臏在齊、齊魏之間沒有約 | ◎減灶設伏：見上表 ／ 不去：求救的那國 −15 |
| chase | 減灶 | 魏（玩家） | 同上 | 電腦的齊設了伏 | ◎輕騎急追：照機會 ／ 等大軍到齊：龐涓 −15、撤圍 |
| pact | 設盟擒將 | 秦 | 341–338 | 商鞅在秦、公子卬在魏、兩國交戰 | ◎伏兵擒住他：公子卬被俘，他帶的兵損失四成；信用 −20、魏 −20 ／ 堂堂正正打：信用 +5 |
| shang | 商君之死 | 秦 | 338–337 | 商鞅在秦 | ◎車裂：商鞅死、本國人忠誠 +12、民心 +5 ／ 保住他：商鞅 +25、本國人 −20、民心 −6 ／ 放他走：商鞅離開、本國人 +6 |
| mencius | 何必曰利 | 魏 | 336–334 | — | ◎覺得不切實際：沒有影響 ／ 省刑罰薄稅斂：金 −.5 賦、民心 +10 |
| xuzhou | 徐州相王 | 魏 | 335–333 | 齊還在 | ◎去朝見齊王：停戰、互相 +25、金 −.2 賦、楚對齊 −30、楚對魏 −5、趙對魏 −10 ／ 不低頭：民心 +3 |
| suqin | 蘇秦說燕 | 燕 | 334–332 | 蘇秦沒有人用、趙還在 | ◎資助他去趙國：金 −.3 賦、蘇秦替燕做事、和趙互相 +20、秦以外 +8、秦 −15 ／ 聽聽就好：沒有影響 |
| bride | 秦女嫁燕 | 燕 | 334–332 | 秦還在、沒有交戰 | ◎娶：和秦互相 +20、金 +.3 賦、趙齊 −8 ／ 回絕：秦 −10、趙齊 +5 |
| plough | 耕事方急 | 趙 | 337–333 春夏 | 大戊午在趙 | ◎下車認錯：大戊午 +15、糧 +.2 收 ／ 照樣出遊：大戊午 −25、民心 −4、其他人 +4 |
| wall | 趙築長城 | 趙 | 333–331 | — | ◎築：金 −.6 賦、兩座邊城城牆 +1 ／ 不築：沒有影響 |
| flood | 決河 | 趙 | 335–328 | 正在打仗、敵軍站在趙的地界 | ◎決河淹敵：趙境內的敵軍損失三成、退回自己的城；最近的城民心 −15、人口 −8% ／ 不做這種事：民心 +3 |
| gate | 時絀舉贏 | 韓 | 335–333 | — | ◎照蓋高門：金 −.35 賦、民心 −6、全體 +6 ／ 停工救旱：糧 −.25 收、民心 +6 ／ 都不做：民心 −3 |
| jade | 楚相丟璧 | 楚 | 333–330 | 張儀還沒出現 | ◎打一頓趕走：沒有影響 ／ 不冤枉人，留他做事：金 −.15 賦、張儀替楚做事、守都城的人 −15 |
| zhangyi | 張儀相秦 | 秦 | 328–326 | 張儀在秦或沒有人用 | ◎拜相：金 −.3 賦、張儀替秦做事、忠誠 85、魏 +10、楚齊 −5 ／ 當客卿就好：張儀 −20 |
| kings | 五國相王 | 魏 | 324–322 | 韓趙燕至少兩國還在 | ◎一起稱王：和韓趙燕互相 +15，秦齊楚 −12 ／ 不出頭：秦齊楚 +4 |
| jixia | 稷下學宮 | 齊 | 340–322 | — | ◎蓋大宅養學士：金 −.6 賦、民心 +2、兩位能人求見 ／ 養不起：沒有影響 |

天災人事 6 件，七國都可能：

| 編號 | 事 | 季節 | 條件 | 選項 |
|---|---|---|---|---|
| drought | 大旱 | 夏 | — | 開倉：糧 −.3 收、民心 +3 ／ 免田賦：金 −.4 賦、民心 +3 ／ 聽天由命：民心 −8、人口 −3% |
| locust | 蝗災 | 秋 | — | 懸賞捕蝗：金 −.25 賦 ／ 放著：糧 −.3 收、民心 −3 |
| breach | 河水決口 | 夏秋 | 有城靠著黃河下游 | 修堤：金 −.35 賦（白圭在就減半）、那座城民心 +5 ／ 往鄰國放：鄰國 −15 ／ 不管：那座城民心 −20、人口 −10% |
| plague | 大疫 | 春冬 | — | 發藥隔離：金 −.25 賦、軍隊少 3% ／ 照常：軍隊少 10%、人口 −4% |
| bumper | 豐年 | 秋 | — | 官府買進：金 −.2 賦、糧 +.5 收 ／ 讓百姓多留：民心 +6、人口 +2% |
| refugee | 流民 | 春夏 | 鄰國在打仗 | 分田安置：金 −.15 賦、一座邊城多 400 戶 ／ 擋在關外：民心 −2 |

## Review Focus

1. 一件事問出來以後，玩家先去做別的（花錢、解雇那個人、把城賠掉、宣戰、停戰），再回來答：說得出為什麼不能選，不能扣成負的，也不能對著不在的人生效。
2. 事情找上門的那一國亡了又復國、那個人死了或被俘、玩家讀到舊存檔（時間已經過了）：不能再問，也不能丟例外。
3. 親自打馬陵打到一半關掉遊戲、再讀檔：從還沒打的時候重來，不會打兩次，也不會白白消失。
4. 選了「繼續打下去」玩到好幾百季：年表、逐年紀錄、大事不能無限長大，圖還畫得下。
5. 引導途中點別的地方、讀別的存檔、回主選單、第一支軍隊被打掉：引導要能自己走下去或跳過，不能卡住也不能擋住介面。

---

### Task 1：逐年的紀錄、大事年表、戰績，存檔版本 5

**Files:** Create `Assets/Scripts/Core/Campaign/World.Annals.cs`；Modify `World.cs`（`Tell`、`Open`）、`World.Season.cs`（`EndSeason`）、`World.Orders.cs`（`Settle`、`Capture`）、`World.Heroes.cs`（`Credit`）、`World.Mood.cs`、`World.League.cs`、`World.Courts.cs`、`SaveFile.cs`；Create `Tests/Core.Tests/save-v4.txt`（用第四階段的程式玩 60 季寫出來，要有條約、合縱、變法）；Test `AnnalsTests.cs`、`SaveFileTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Year { public int Season; public int[] Towns; }        // 七國照 States.Order 的順序，最後一個是小國和叛民合計
// World：
public List<Year> Years;                 // 開局一筆，之後每年春天一筆，最多 200 筆，滿了就隔一筆丟一筆
public List<(int Season, string Text)> Epic;      // 大事年表：亡國、復國、攻下都城、滅周、獨大、合縱成立、史事；最多 200 條
public int Won, Lost, Took, Gave;        // 玩家打贏、打輸幾仗，攻下、丟了幾座城
public string Star; public int StarMerit;         // 玩家功勞最高的人，死了也算
private void Mark(string text);          // Tell 加上寫進 Epic
```

- [ ] 測試 `AnnalsTests`：開局就有一筆而且加起來 40 城；過一年多一筆；攻下一座城，下一筆的數字跟著變；`Years` 超過 200 筆時變少、頭尾都還在、順序沒亂；亡國、復國、攻下別國都城、滅周、獨大、合縱成立都寫進 `Epic`，攻下普通的城沒有；玩家打贏、打輸、攻下、丟城各加一，別國之間的不算；功勞最高的人戰死以後還在。
- [ ] 測試 `SaveFileTests`：版本 5 寫讀一樣；`save-v4` 讀得進來，從讀進來的那一季開始記；亂改一個字 300 次不當掉。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 2：一件事的骨架：什麼時候來、怎麼答、電腦怎麼選

**Files:** Create `Assets/Scripts/Core/Campaign/Tale.cs`（`Tale`、`Option`、`Deed`）、`World.Tales.cs`、`Regent.Tales.cs`；Modify `World.Season.cs`（`EndSeason` 最後、`EndTurn`）、`World.cs`（`Realm.Told`）、`SaveFile.cs`；Test `TaleTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Deed { public string Say(World w, string realm); public string Bar(World w, string realm); public double Worth(World w, string realm); internal void Do(World w, string realm); }
// 工廠：Gold(double 賦) Grain(double 收) Mood(int) MoodAt(Func<World,string,Town>, int) Folk(double) FolkAt(…, double) Faith(string 誰, int) Others(int, params string[] 除了誰) Natives(int)
//       Mind(int, params string[] 哪些國) Both(int, params string[]) Trust(int) Slain(string) Gone(string) Come(string, int 忠誠) Lure(int) Walls(int) Truce(string) Troops(double)
public sealed class Option { public string Text, News; public bool Past; public Deed[] Deeds; }        // News 是大事年表的那一行
public sealed class Tale { public string Id, Title, Realm, Source; public int From, Until; public int[] Seasons; public Func<World, string, bool> When; public Func<World, string, string> Story; public Option[] Options; }
// World：
public string Affair;                    // 等玩家決定的那一件（Tale.Id），沒有是 null
public Dictionary<string, int> Told;     // 史事發生過的，和是哪一季
public string Bar(Option o);             // 這個選項現在為什麼不能選，null 是可以
public string Answer(int option);        // 玩家回答；電腦走同一條路 Resolve(tale, realm, option)
// Regent：
public static int Choose(World w, string realm, Tale t);
```

- [ ] 測試：史事只在它的年份和條件成立時來，一局最多一次；兩件之間隔 3 季；玩家的事停在 `Affair` 等回答，電腦的當場決定並寫進年表；付不起的選項說得出原因、選了不生效；沒回答就結束這一季，等於選 `Regent.Choose` 那一個；`Deed` 每一種各一個斷言：說明文字裡的數字和實際改變的一樣；金和糧不會變負的；民心、忠誠、態度、信用夾在範圍內；找上門以後那個人不在了，選項說得出原因；`Affair` 存檔讀檔還在。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 3：史事和天災的內容

**Files:** Create `Assets/Scripts/Core/Campaign/Tales.cs`；Modify `World.Tales.cs`；Test `TaleTests.cs`

- 內容照上面兩張表。每一件的經過二到四句，用白話；史事都有 `Source`，格式和 `Roster` 的出處一樣。
- [ ] 測試：每一件都造得出一個讓它發生的局面，每一個選項都能選、選了不丟例外、之後存檔讀檔一樣、再玩 8 季不出錯；每一件至少有一個不用付錢糧的選項；史事都有出處、年份在 350 到 320 之間；`Past` 每一件最多一個；商鞅死了就不再有「設盟擒將」，張儀跟了楚就沒有「張儀相秦」；人名都在 `Roster` 裡。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 4：馬陵

**Files:** Modify `Tales.cs`、`World.Tales.cs`；Test `MalingTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Trap { public string Prey; public Hero Bait; public Host Chasers, Ambushers; }      // 誰向齊求救、龐涓、兩邊的軍隊；湊不成是 null
public Trap Maling();
public static double Snare(Trap t);      // 伏擊成功的機會
public string Spring(bool won, bool slain, bool lost);      // 親自打完：贏了沒有、龐涓死了沒有、我方主將死了沒有
```

- [ ] 測試：條件少一個就不成立（龐涓在城裡待命、孫臏被俘、齊魏有約、魏沒在打仗）；成功的機會照公式；成功和失敗的結果照表；魏正在圍的城解圍；太子申還沒出現時不會丟例外；玩家是魏時會先問「減灶」，選等大軍就沒有伏擊；親自打的三種結果；結果寫進年表；打完存檔讀檔一樣。
- [ ] 失敗 → 實作 → 通過 → 提交。

### Task 5：電腦和平衡

**Files:** Modify `Regent.Tales.cs`、`tools/campaign/Program.cs`；數字回寫 `docs/strategy-map/plan.md`

- `tools/campaign -- play` 多印：每件事幾局裡發生幾次、每個選項被選幾次。
- [ ] 量 160 局（種子和第四階段一樣）：不出錯；七國第一名的分佈和第四階段比，沒有一國掉一半以上，也沒有超過三成；每一件史事在條件成立的局裡至少五成會發生；每一件事沒有一個選項被電腦選超過九成五，做不到的列出來說明；一季最久的時間不比第四階段慢一成以上。
- [ ] 替身玩家七國各 8 局，不出錯。
- [ ] 調完 → 測試照舊 → 提交。

### Task 6：介面：史事的表單、從大地圖打馬陵

**Files:** Create `Assets/Scripts/Game/Hud.Tales.cs`；Modify `Hud.Realm.cs`（`SeasonNews`、`RealmEscape`、`AskEndSeason`、右下角的提醒）、`ZhanguoGame.Realm.cs`、`ZhanguoGame.cs`（`Finish`）、字型

- 換季的消息先說史事，答完再說談判，最後才是一般消息。
- 表單：標題左邊一方朱印寫「史事」或「天災」；經過；每個選項一整排，左邊是做法，底下是結果，史書上的做法標「史書如此」；付不起的變暗，寫原因；最底下小字寫出處。可以「先看看地圖」，右下角留一顆提醒鈕，結束這一季前再問一次。
- 馬陵選「減灶設伏」再問「親自指揮」或「交給田忌和孫臏」，寫出機會；親自指揮前自動存檔；打完的戰果頁按了回大地圖。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 7：結局畫面

**Files:** Create `Assets/Scripts/Game/Hud.Ending.cs`、`Assets/Scripts/Core/Campaign/Epilogue.cs`；Modify `Hud.Realm.cs`（`RealmEnd`、`ShowNews`）、字型；Test `AnnalsTests.cs`

**Interfaces — Produces:**
```csharp
public static class Epilogue { public static (string Title, string Text) Of(World w); }      // 標題和結語，會對照真正的歷史
```

- 左邊：各國城數隨年份的疊色圖（先讀 dataviz 技能再畫），七國照國色，指到哪一年寫出那一年各國幾城；右邊：打了幾年、贏輸幾仗、攻下和丟掉幾城、功勞最高的人；下面：大事年表，可以捲。
- 「大事」那張表加一頁「各國的興衰」，玩到一半也看得到同一張圖。
- [ ] 測試：四種結局、七國，各有不空的標題和結語，結語裡的年份對；沒有城的國家不會丟例外。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 8：新手引導

**Files:** Create `Assets/Scripts/Core/Campaign/Guide.cs`、`Assets/Scripts/Game/Hud.Guide.cs`；Modify `ZhanguoGame.Realm.cs`、`Hud.Realm.cs`（操作說明加「新手引導」）、字型；Test `GuideTests.cs`

**Interfaces — Produces:**
```csharp
public sealed class Eyes { public int Town = -1, Host = -1; public double Roamed; public string Sheet; }      // 玩家現在看到什麼
public sealed class Step { public string Title, Text, Spot; }
public sealed class Guide { public Guide(World w); public int At; public Step Now { get; } public bool Look(World w, Eyes e); public void Skip(); }      // Look 回傳 true 是進到下一步
```

- 十步：看地圖 → 點都城 → 蓋一樣東西 → 招一隊兵 → 選軍隊 → 走一步 → 看武將 → 看外交 → 結束這一季 → 怎麼算贏。做到就自己往下；每一步都能「跳過這一步」，也能「不用教了」。
- 右下角一塊小牌子，指著要按的地方的東西會有一圈慢慢閃的金框。第一次開新局自動開始，看過就不再出現；操作說明裡可以重看。進度記在 PlayerPrefs。
- [ ] 測試：十步依序做到就走完；已經做過的（讀舊存檔、城裡早就在蓋東西）自動跳過；沒有軍隊時跳過軍隊的兩步；做別的事不會倒退；七國都走得完。
- [ ] Unity 端編譯檢查、字型檢查通過 → 提交。

### Task 9：自動檢查、文件、發佈

- [ ] `SelfCheck` 加：一件史事的表單、從大地圖打馬陵、結局畫面、引導，各一張；`release.yml` 的張數跟著改。
- [ ] 取回 `preview.yml` 打包看畫面，修到好，再刪掉。
- [ ] README、plan.md 補規則和量到的數字。
- [ ] 整個分支由新的 reviewer 看一次，修完。
- [ ] 四份測試全過 → 推 `main` → 確認那一版真的發佈。
