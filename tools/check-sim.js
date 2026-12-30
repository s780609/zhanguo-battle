/* 確認 sim.js 仍可在 Node 載入，並能把一場自由會戰打到分出勝負 */
const assert = require('assert');
const { createBattle, fieldScenario, step, battleResult, nearestFoe, orderAttack, DT } = require('../sim.js');
const w = createBattle(fieldScenario('wei', 'qin', 'plain'));
for (const u of w.units) if (u.side === 0) { u.auto = true; const f = nearestFoe(w, u, true); if (f) orderAttack(w, u, f); }
const max = 20 * 60 / DT; let n = 0;
while (!w.over && n < max) { step(w); w.events.length = 0; n++; }
const r = battleResult(w);
assert.notStrictEqual(r.winner, null, `打了 ${Math.round(n * DT)} 秒還沒分出勝負`);
console.log(`sim ok（${r.seconds} 秒，${r.winner ? '敵' : '我'}方勝）`);
