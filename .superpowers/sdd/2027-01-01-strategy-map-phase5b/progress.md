# SDD ledger — plan: docs/superpowers/plans/2027-01-01-strategy-map-phase5b.md
Task 1-4: complete（AidTests 19/19；量測 join 240 場）
Ruling: 援軍算 0.7（計畫先寫 0.85） — 真打 240 場量到最合的是 0.7 — 猜錯的話自動結算對有援軍的一方太嚴或太鬆
Ruling: 用「把一支軍隊拆一半晚到」量，不用大局裡真的有援軍的仗 — 大局裡的援軍大小差太多，勝負多半早就定了，量不出折扣 — 猜錯的話大小很懸殊的援軍會量不準
Ruling: 別國自己的仗不會把玩家的軍隊拉進去 — 玩家沒下命令，兵不該自己少掉 — 猜錯的話盟友會覺得玩家袖手旁觀
Ruling: 找援軍和電腦試算勝算用同一段程式 — 電腦試算機會也要用同一套 — 幾乎沒有代價
Final: fixed 援軍沒有退路時整支消失 — A_friend_with_no_way_home_stays_instead_of_vanishing RED→GREEN
Final: fixed 雙方援軍互為盟友、困在盟友城裡、有援軍的城太早投降（審查中途筆記 A、C、D）— 三個測試 RED→GREEN
Final: minor (deferred): 困在盟友城裡的軍隊不能去幫忙打仗，可是下令行軍卻走得出去
Final: minor (deferred): 盟國的援軍在戰場上穿我們的顏色、打我們的旗，認不出是誰的兵
Final: minor (deferred): 自動結算讓主力和援軍傷亡比例一樣；真打時常是主力傷得重、援軍傷得少
Final: minor (deferred): 不能叫附近的軍隊別來幫忙
