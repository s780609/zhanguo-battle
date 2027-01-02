# 大戰略 5b：兩軍會師、援軍中途進場 實作計畫

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 打仗的地方附近有自己人或盟友的軍隊，就會趕來參戰；戰場上看得到他們晚一點從哪一邊進場，自動結算也算進去。

**Architecture:** `World.Next()` 填雙方時順便找援軍，放在 `Side.Aid`；`Clash.Open` 用戰鬥那邊的 `Army.Reinforce` 排進戰場；`Odds`、`Regent`、`World.Settle` 都把援軍當成那一方的第二支軍隊。

**Tech Stack:** C# 9、NUnit、Unity 6000.7.1f1。

**Spec:** `docs/strategy-map/plan.md` 第五階段、`docs/strategy-map/battle-needs.md` 第 5 項。

## Global Constraints

- `Core`、`Art` 不能用 UnityEngine；Game 用不到 Core 的 internal；不改戰鬥規則和模型。
- 改規則先寫測試；介面文字改過要重跑 `python3 tools/build_text.py`；全部用繁體中文，介面稱人用「他們」。
- 一方最多兩支軍隊、20 隊（戰鬥那邊的上限）。

## 決定

1. **誰會來**：離戰場 30 公里內（`World.Hear`），和敵方真的開打了（`Hostile`），而且是同一國，或和我方有盟約、在同一個合縱裡。一方最多一支，挑戰力最大的；一樣大挑編號小的。
2. **誰不會來**：人在被圍的城裡（出不來）、本來就是這場仗的軍隊、上不了場（沒有人或補給見底一個都上不了）。正在圍別座城的也會來，打完再回去圍。
3. **城裡的守軍**：守方是城時，同一座城裡的軍隊本來就算在一起，不再算援軍；別的軍隊從城外來，打圍城的人。
4. **多久到**：90 秒加上每公里 3 秒，最多 180 秒。
5. **從哪邊來**：照大地圖上的方位，以那一方面向敵人來說，左、右、後方、敵人背後各佔四分之一圈。
6. **自動結算**：援軍晚到，戰力打折算（`Odds.LateShare`，先 0.85，用 `tools/campaign join` 量了再改）；傷亡比例和主力一樣算。
7. **打完**：援軍的傷亡、主將生死、功勞（一半）都照算；輸了一起退回城裡，收兵就各退半季的路。
8. **玩家**：盟國的援軍在戰場上也聽玩家指揮；別國自己的仗不會把玩家的軍隊拉進去：玩家沒下命令，兵不該自己少掉。
9. **電腦**：要不要打、要不要強攻、要不要退，都用「連援軍一起算」的機會。

## Review Focus

1. 同一支軍隊一季裡被拉去打好幾場：每場都用當時剩下的兵，不會死兩次或憑空變多。
2. 援軍打光或主將戰死、被俘後，地圖上的軍隊、圍城、存檔都一致。
3. 盟國來幫玩家，打完不會因此變成敵人、也不會被玩家的敵人算成玩家。
4. 輸的一方被圍在城裡，城外的援軍退走，城照樣丟。
5. 雙方各有一支援軍、雙方都滿十隊，戰場排得下、跑得動。

---

### Task 1: 找援軍

**Files:** Modify `Clash.cs`、`World.Orders.cs`；Create `Tests/Core.Tests/AidTests.cs`

**Interfaces:** Produces `Side.Aid`（Side）、`Side.Late`（double 秒）、`Side.From`（Approach）、`void World.Help(Clash c)`（`Next()` 呼叫）

- [ ] 測試：`A_friend_nearby_comes_to_help`、`Nobody_comes_from_a_besieged_town_or_from_too_far`、`Allies_come_only_when_they_are_at_war_too`、`Only_the_strongest_one_comes`、`They_come_from_where_they_stand`（四個方位）、`The_nearer_the_sooner`。
- [ ] 紅 → 實作 → 綠 → 提交。

### Task 2: 戰場和打完

**Files:** Modify `Clash.Battle.cs`、`World.Orders.cs`（`Settle`）、`Odds.cs`（`Roll`）

**Interfaces:** `Outcome.Left/Guard/LeadAlive` 長度 4，索引 2、3 是雙方的援軍，沒有就是 null／0／true；`Side Clash.Of(int i)`

- [ ] 測試：`The_friend_arrives_on_the_field`（`Battle.Coming` 的時間、方向、隊數）、`Everyone_takes_their_losses_home`（真打一場，兩支都對得回來）、`When_they_lose_both_go_home`、`A_dead_friend_is_buried`、`The_same_army_can_help_twice`、`The_town_still_falls`；自動結算各跑 200 次存檔讀得回來。
- [ ] 紅 → 實作 → 綠 → 提交。

### Task 3: 勝算和電腦

**Files:** Modify `Odds.cs`、`Regent.cs`、`tools/campaign/Program.cs`

- [ ] `tools/campaign join [場數]`：收集大局裡有援軍的仗，真打和公式比；改 `LateShare`。
- [ ] 測試：`Help_makes_winning_likelier`、`The_regent_counts_on_help`（一支打不過、兩支打得過的才打）、`The_regent_fears_help`。
- [ ] `play` 兩個年代重量平衡；提交。

### Task 4: 介面、自動檢查、發佈

**Files:** Modify `Hud.Realm.cs`、`ZhanguoGame.Realm.cs`、`SelfCheck.cs`、`release.yml`、`README.md`、`plan.md`

- [ ] 開戰頁雙方各列出援軍：誰、多少人、多久到、從哪邊來；戰果分開列人數。
- [ ] 自動檢查：從大地圖打一場有援軍的仗，截一張圖。
- [ ] `build_text.py`、`u5.sh`、全套、試打包、審查、修正、發佈。
