# 大地圖 5a：親自攻城、守城 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 強攻和守城可以親自指揮，打的是戰鬥那邊做好的攻城戰場；自動結算說的勝算和真的打出來的差不多。

**Architecture:** 規則仍全在 `Core/Campaign`。`Clash` 決定用哪張戰場、帶什麼器械，把大地圖的主將能力和軍隊狀況寫進 `Squad`；打完照舊由 `Clash.Read` → `World.Settle` 帶回來。自動結算用 `tools/campaign -- storm` 真的打很多場量出來的數字。

**Tech Stack:** C# 9、Unity 6000.7.1f1、NUnit（net8.0）

**Spec:** `docs/strategy-map/plan.md` 4.3、4.4、第五階段；`docs/strategy-map/battle-needs.md` 第 1、2、4 項；`docs/siege/design.md`

## Global Constraints

- `Core`、`Art` 不能用 UnityEngine；Game 用不到 Core 的 internal。
- 不改戰鬥規則（`Battle*`、`Besieger`、`Warden`、`Fort`、`Army`）和模型；不合用就寫進 `battle-needs.md`。
- 改規則先寫測試。註解、文件、commit 用繁體中文；介面稱人用「他們」。
- 改過介面文字要重跑 `python3 tools/build_text.py`。

## 決定

1. 城牆 1 到 3 級：`siege:<種子>:<等級>`，玩家守城時加 `:0`。種子由城決定，同一座城每次都一樣。
2. 沒有城牆（0 級）：打野戰，百姓拿起傢伙一起守，讓守方多出 `Rampart[0]` 那麼多戰力。這些人打完就散，不算進守軍。
3. 器械：一輛衝車、四架雲梯；主將擅長攻城（`Trait.Breach`）是兩輛、六架。
4. 主將的統、勇直接寫進 `Squad.Command`、`Squad.Valor`，裨將是 30；法令和特性那一點點仍用多幾名親衛代替。
5. 斷糧和久圍：補給低於 30，少一點扣一點士氣（最多 30）；被圍的城存糧剩不到一半扣 10，剩一季扣 20。自動結算每 10 點少 2.4% 戰力（扣 20 點勝率約三成三，是戰鬥那邊量到的）。
6. 時間到還沒攻下算守方贏，和自動結算打輸一樣解圍回城。
7. 城牆在自動結算值幾倍、攻城的勝負有多看運氣，照 `storm` 量到的改。電腦判斷要不要強攻用同一個函式。

## Review Focus

1. 玩家守城：攻守兩邊對調、地圖轉向、打輸了城真的丟、打贏了圍城的軍隊真的走。
2. 守軍只剩幾個人、只有守軍沒有駐軍、駐軍加守軍滿十隊。
3. 全是車騎的軍隊強攻有牆的城：戰場上爬不了牆，自動結算也不能比較容易贏。
4. 攻到一半收兵、時間到、主將戰死：軍隊、俘虜、圍城狀態都一致。
5. 舊存檔裡已經在等的強攻讀回來也能親自打。

---

### Task 1: 量測工具

**Files:** Modify `tools/campaign/Program.cs`

**Interfaces:** Produces `storm [場數] [等級] [倍數] [種子]`：從電腦互打的大局裡，收集真的會發生的強攻編制，調成指定的戰力倍數，用 `Clash.Open` 打完，印出勝率、`Odds` 說的勝率。

- [ ] 先做 Task 2 的 `Open`，再接這支工具；印出場數、誤差。

### Task 2: 攻城的戰場

**Files:** Modify `Clash.cs`、`Clash.Battle.cs`、`World.Orders.cs`；Create `Tests/Core.Tests/StormFieldTests.cs`

**Interfaces:** Produces `Clash.Level`（城牆等級，`Next()` 填）、`string Clash.FieldFor(string player)`、`int Clash.Rams`、`int Clash.Ladders`、`Side.Low`（開戰士氣少幾點）

- [ ] 測試 `A_storm_is_fought_on_the_walls_of_that_town`：攻方、守方各開一次，`Map.Fort.Level`、`Fort.Holder`、`Rams`、`Ladders`、`Limit` 對；同一座城兩次同一張圖。
- [ ] 測試 `A_town_without_walls_is_defended_by_its_people`：0 級是野戰圖，守方隊數多、戰力約 `Rampart[0]` 倍，`Read` 不把他們算進守軍。
- [ ] 測試 `The_captain_brings_his_own_skills`：`Command`、`Valor` 是主將的，裨將 30，親衛數不再因統率變多。
- [ ] 測試 `Hungry_troops_start_low`：補給 10 → `Spirit` 20；存糧剩一季 → 20；`Odds.Chance` 跟著降。
- [ ] 測試 `The_result_comes_back_to_the_map`：真的打完一場攻、一場守，`Settle` 後城、軍隊、圍城狀態一致；收兵、時間到也各一次。
- [ ] 跑 → 紅；實作；跑 → 綠；提交。

### Task 3: 自動結算照量到的改

**Files:** Modify `Odds.cs`、`World.cs`（`Rampart`）、`Regent.cs`；Test `OddsTests.cs`、`RegentTests.cs`

- [ ] 三級城牆各量三個倍數以上，每點至少 80 場；算出五成的倍數和斜率。
- [ ] 測試 `The_odds_of_a_storm_match_the_measured_battles`：寫下量到的點，公式差不超過 12 個百分點。
- [ ] 跑 → 紅；改公式；跑 → 綠；`play` 兩個年代重量平衡，第一名和亡國率沒有離開 6c 的範圍；提交。

### Task 4: 介面、引導、自動檢查

**Files:** Modify `Hud.Realm.cs`、`ZhanguoGame.Realm.cs`、`Guide.cs`、`SelfCheck.cs`、`release.yml`、`README.md`、`plan.md`

- [ ] 開戰頁：強攻、守城都有「親自指揮」；寫城牆幾級、器械幾架、士氣少幾點的原因。
- [ ] 進場畫面寫「某城」；戰果寫攻下、守住、時間到。
- [ ] 自動檢查：從大地圖親自攻一座有牆的城、守一座城，各一張截圖，打完回大地圖狀態對。
- [ ] `build_text.py`、`uc.sh`、全套測試；試打包看截圖；審查；修正；發佈。
