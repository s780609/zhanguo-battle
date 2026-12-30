/* 自由會戰的選兵規則：預算、可選兵種、電腦的自動編制，以及任何編制排出來都不重疊、不出界 */
const assert = require('assert');
const S = require('../sim.js'), { createBattle, fieldScenario, TYPES, STATES, COST } = S, { BUDGETS, MAX_UNITS, roster, armyCost, autoPicks, unitSize } = S;
let seed = 3; Math.random = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const count = p => Object.values(p).reduce((a, b) => a + b, 0), ids = Object.keys(STATES);

assert.deepStrictEqual(BUDGETS, [1000, 1500, 2000]); assert.strictEqual(MAX_UNITS, 10);
for (const id of ids) {
  const r = roster(id); assert.deepStrictEqual(r.slice(0, 6), ['ji', 'dao', 'dun', 'nu', 'qi', 'che'], id + ' 的一般兵種'); assert.deepStrictEqual(r.slice(6), [STATES[id].elite], id + ' 只能多選自己的特色兵');
  for (const B of BUDGETS) { const p = autoPicks(id, B), c = armyCost(p);
    assert(c <= B, `${id} 的自動編制超出預算（${c} > ${B}）`); assert(count(p) <= MAX_UNITS, `${id} 的自動編制超過 ${MAX_UNITS} 隊`); assert(Object.keys(p).every(t => r.includes(t)), id + ' 的自動編制用了不能選的兵種');
    assert(c >= B * .85, `${id} 的自動編制只花了 ${c}／${B}，對手會佔便宜`); assert(p[STATES[id].elite] >= (B < 1500 ? 1 : B < 2000 ? 2 : 3), `${id} ${B} 金的自動編制特色兵太少（${p[STATES[id].elite]} 隊）`); assert(p[STATES[id].elite] >= 1 && (p.ji || p.dao || p.dun), id + ' 的自動編制應該有特色兵和一般步兵'); }
}
assert.strictEqual(armyCost({ ji: 2, che: 1 }), COST.ji[0] * 2 + COST.che[0]); assert.strictEqual(unitSize('ji'), 80); assert.strictEqual(unitSize('qi'), 40); assert.strictEqual(unitSize('che'), 12); assert.strictEqual(unitSize('beidi'), 56);

/* 排陣：我方照 picks，敵方由電腦配；主將隊免費必帶；楚多一隊不花錢的後戟 */
const check = (w, what) => { const b = w.sc.bounds;
  for (const m of w.men) { assert(m.x >= b.x0 && m.x <= b.x1 && m.z >= b.z0 && m.z <= b.z1, what + '：有人站在界外'); assert(m.u.side ? m.z < -8 : m.z > 8, what + '：有人排到對面去了'); }
  for (let i = 0; i < w.units.length; i++) for (let j = i + 1; j < w.units.length; j++) { const u = w.units[i], v = w.units[j]; if (u.side !== v.side) continue; for (const m of u.men) for (const o of v.men) assert(Math.hypot(m.x - o.x, m.z - o.z) > .9, `${what}：「${u.name}」和「${v.name}」疊在一起`); }
  for (const s of [0, 1]) { const names = w.units.filter(u => u.side === s).map(u => u.name); assert.strictEqual(new Set(names).size, names.length, what + '：隊名重複 ' + names); assert.strictEqual(w.units.filter(u => u.side === s && u.general).length, 1, what + '：每邊要有一隊主將'); } };
{ const picks = { nu: 3, qi: 2, ji: 1 }, w = createBattle(fieldScenario('qin', 'wei', 'plain', { budget: 1500, picks: [picks, null] })), mine = w.units.filter(u => u.side === 0 && !u.general);
  assert.deepStrictEqual(mine.map(u => u.type).sort(), ['ji', 'nu', 'nu', 'nu', 'qi', 'qi']); assert(mine.every(u => u.n0 === unitSize(u.type))); check(w, '自選編制');
  const foe = w.units.filter(u => u.side === 1 && !u.general), want = autoPicks('wei', 1500); assert.strictEqual(foe.length, count(want), '敵方應該用同樣的預算自動編制'); }
{ const w = createBattle(fieldScenario('chu', 'qin', 'plain', { budget: 1000, picks: [{ dao: 2 }, null] })), mine = w.units.filter(u => u.side === 0 && !u.general); assert.deepStrictEqual(mine.map(u => u.type).sort(), ['dao', 'dao', 'ji'], '楚國應該多一隊不花錢的戟兵'); }
check(createBattle(fieldScenario('qin', 'wei', 'plain', { budget: 1000, picks: [{}, null] })), '只帶主將');
for (const id of ids) for (const B of BUDGETS) check(createBattle(fieldScenario(id, id === 'qin' ? 'wei' : 'qin', 'plain', { budget: B })), `${id} ${B} 金自動編制`);
for (let k = 0; k < 40; k++) { const id = ids[k % 7], r = roster(id), p = {}; let n = 1 + Math.floor(Math.random() * MAX_UNITS); while (n-- > 0) { const t = r[Math.floor(Math.random() * r.length)]; p[t] = (p[t] || 0) + 1; }
  check(createBattle(fieldScenario(id, 'han', ['plain', 'pass', 'river'][k % 3], { budget: 2000, picks: [p, p] })), `隨機編制 ${JSON.stringify(p)}`); }
for (const t of ['ji', 'dao', 'dun', 'nu', 'qi', 'che']) check(createBattle(fieldScenario('qin', 'wei', 'plain', { budget: 2000, picks: [{ [t]: MAX_UNITS }, { [t]: MAX_UNITS }] })), `十隊${TYPES[t].name}`);
/* 再怪的編制也要打得完，不能出錯或卡住 */
for (const [what, mine] of [['只帶主將', {}], ['十隊戰車', { che: 10 }], ['十隊弩兵', { nu: 10 }], ['四騎六盾', { qi: 4, dun: 6 }]]) { seed = 11;
  const w = createBattle(fieldScenario('qin', 'wei', 'plain', { budget: 1500, picks: [mine, null] })); for (const u of w.units) u.cmd = true;
  let n = 0; while (!w.over && n++ < 25 * 60 / S.DT) { S.step(w); w.events.length = 0; } assert(w.over, `「${what}」打了二十五分鐘還沒分出勝負`); }
console.log('army ok');
