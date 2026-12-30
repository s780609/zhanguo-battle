/* 士氣與推擠的規則檢查：把部隊擺成指定的傷亡與壓力，看十秒內會不會潰逃。兩軍相隔很遠、不下命令，所以沒有戰鬥干擾。 */
const assert = require('assert');
const { createBattle, fieldScenario, step, TYPES, DT } = require('../sim.js');
let seed = 7; Math.random = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };

function hold({ pick, loss, stress, killLead = false, secs = 10 }) {
  const w = createBattle(fieldScenario('wei', 'qin', 'plain')); for (const u of w.units) u.cmd = false;
  const u = w.units.find(pick); assert(u, '找不到指定的部隊');
  const kill = Math.round(u.n0 * loss), victims = u.men.filter(m => !m.lead).slice(0, kill); if (killLead) victims[0] = u.men.find(m => m.lead);
  u.men = u.men.filter(m => !victims.includes(m)); w.men = w.men.filter(m => !victims.includes(m));
  for (let t = 0; t < secs; t += DT) { u.stress = stress; step(w); w.events.length = 0; if (u.rout) return false; }
  return true;
}
const foot = u => u.side === 0 && u.type === 'ji', general = u => u.side === 0 && u.general, HEAVY = 60;

assert(hold({ pick: foot, loss: .4, stress: HEAVY }), '戟兵折損四成、壓力很大時就潰逃了，太容易');
assert(hold({ pick: foot, loss: .7, stress: 0 }), '戟兵折損七成但沒有壓力，不該潰逃');
assert(!hold({ pick: foot, loss: .6, stress: HEAVY }), '戟兵折損六成、壓力很大還不潰逃，變成不會潰逃了');
assert(!hold({ pick: foot, loss: .92, stress: 0 }), '戟兵只剩不到一成還不潰逃');
assert(hold({ pick: general, loss: .7, stress: HEAVY }), '主將還在，將軍隊折損七成就潰逃了');
assert(!hold({ pick: general, loss: .7, stress: HEAVY, killLead: true }), '主將陣亡、折損七成、壓力很大，將軍隊應該會潰逃');

{ const w = createBattle(fieldScenario('wei', 'qin', 'plain')), g = w.units.find(general), c = w.units.find(u => u.side === 0 && u.type === 'qi' && !u.general) || g;
  assert(g.men.every(m => m.hp >= TYPES[g.type].hp * 1.4), '將軍隊的親衛應該比一般騎兵耐打（生命至少一點四倍）'); }

{ /* 騎兵擠到戰車身上：戰車幾乎不動，讓開的是騎兵 */
  const w = createBattle(fieldScenario('wei', 'qin', 'plain')); for (const u of w.units) u.cmd = false;
  const che = w.units.find(u => u.side === 0 && u.type === 'che').men[0], horse = w.units.find(u => u.side === 0 && u.T.cav && !u.T.big).men[0];
  const x0 = che.x, z0 = che.z; horse.x = che.x + .6; horse.z = che.z + .3; step(w);
  const moved = Math.hypot(che.x - x0, che.z - z0), away = Math.hypot(horse.x - che.x, horse.z - che.z);
  assert(moved < .2, `騎兵一擠，戰車被推開了 ${moved.toFixed(2)} 公尺`); assert(away > 1.5, `騎兵沒有被戰車擠開（相距 ${away.toFixed(2)}）`); }

console.log('morale ok');
