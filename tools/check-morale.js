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

assert(hold({ pick: foot, loss: .55, stress: HEAVY }), '戟兵折損五成五、壓力很大時就潰逃了，太容易');
assert(hold({ pick: foot, loss: .7, stress: 0 }), '戟兵折損七成但沒有壓力，不該潰逃');
assert(hold({ pick: foot, loss: .85, stress: 0 }), '戟兵折損八成五但沒有壓力，不該潰逃');
assert(!hold({ pick: foot, loss: .75, stress: HEAVY }), '戟兵折損七成五、壓力很大還不潰逃，變成不會潰逃了');
assert(!hold({ pick: foot, loss: .95, stress: 0 }), '戟兵只剩兩個人還不潰逃');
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

{ /* 自由會戰的邊界兩軍都要守：敵方不能退到界外讓人打不到 */
  const w = createBattle(fieldScenario('wei', 'qin', 'plain')); for (const u of w.units) u.cmd = false;
  const m = w.units.find(u => u.side === 1 && u.type === 'che').men[0]; m.z = w.sc.bounds.z1 + 6; step(w);
  assert(m.z <= w.sc.bounds.z1 + .01, `敵方戰車跑到界外了（z = ${m.z.toFixed(1)}，邊界 ${w.sc.bounds.z1}）`); }

{ /* 人數：每隊都是原本的兩倍；開局時各隊不能疊在一起，也不能站到界外 */
  const { MALING, STATES } = require('../sim.js');
  const apart = (w, name) => { for (const u of w.units) for (const v of w.units) if (u.side === v.side && u !== v && w.units.indexOf(u) < w.units.indexOf(v)) for (const m of u.men) for (const o of v.men)
    assert(Math.hypot(m.x - o.x, m.z - o.z) > .9, `${name}：開局時「${u.name}」和「${v.name}」疊在一起`); };
  for (const st of Object.keys(STATES)) { const w = createBattle(fieldScenario(st, st === 'qin' ? 'wei' : 'qin', 'plain')), b = w.sc.bounds;
    for (const u of w.units.filter(u => u.side === 0)) { const want = u.general ? 32 : u.type === 'che' ? 12 : u.type === 'qi' ? 40 : u.T.cav ? 56 : 80; assert.strictEqual(u.n0, want, `${st} 的「${u.name}」應有 ${want} 人，實際 ${u.n0}`); }
    for (const m of w.men) assert(m.x >= b.x0 && m.x <= b.x1 && m.z >= b.z0 && m.z <= b.z1, `${st}：開局就有人站在界外`); apart(w, st); }
  const w = createBattle(MALING); for (const u of w.units) assert.strictEqual(u.n0, u.general ? (u.side ? 36 : 44) : 92, `馬陵的「${u.name}」人數是 ${u.n0}`); apart(w, '馬陵');
  const amb = w.units.filter(u => u.side === 0 && !u.general && u.name !== '堵口'); for (const u of amb) for (const m of u.men) assert(Math.abs(m.x - require('../sim.js').road(m.z)) > 20, `馬陵：伏兵「${u.name}」站到谷底路上了`); }

{ /* 節奏：固定亂數下電腦互打一場，不能太快打完，也不能拖到打不完 */
  seed = 20; const w = createBattle(fieldScenario('wei', 'qin', 'plain')); for (const u of w.units) u.cmd = true;
  let n = 0; while (!w.over && n++ < 20 * 60 / DT) { step(w); w.events.length = 0; }
  assert(w.over, '打了二十分鐘還沒分出勝負'); assert(w.t > 170, `一場會戰 ${Math.round(w.t)} 秒就打完，節奏太快`); assert(w.t < 480, `一場會戰拖了 ${Math.round(w.t)} 秒，太慢`); }

console.log('morale ok');
