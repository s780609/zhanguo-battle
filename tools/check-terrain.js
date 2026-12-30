/* 自由會戰的地圖大小和樹林：樹林在界內、走得進去，並且真的有效果；開局沒有人站在林子裡 */
const assert = require('assert');
const S = require('../sim.js'), { createBattle, fieldScenario, setMap, step, orderMove, height, wood, WOODS, GROVE, TYPES, STATES, BUDGETS, FIELDS, DT } = S;
let seed = 5; Math.random = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
const maps = Object.keys(FIELDS), ids = Object.keys(STATES);

for (const map of maps) { const b = fieldScenario('qin', 'wei', map).bounds; setMap(map);
  assert((b.x1 - b.x0) * (b.z1 - b.z0) >= 2 * 168 * 208, map + '：戰場面積至少要是原本的兩倍');
  assert(WOODS[map].length >= 4, map + '：樹林太少');
  for (const [x, z, rx, rz] of WOODS[map]) { assert(x - rx >= b.x0 && x + rx <= b.x1 && z - rz >= b.z0 && z + rz <= b.z1, `${map}：樹林 (${x}, ${z}) 有一部分在界外`); assert.strictEqual(wood(x, z), 1); }
  for (const [x, z] of WOODS[map]) assert(wood(-x, -z) === 1, `${map}：樹林 (${x}, ${z}) 對面沒有對稱的一片，不公平`);
  if (map !== 'pass') for (const x of [b.x0, b.x1]) for (const z of [b.z0, 0, b.z1]) assert(Math.abs(height(x, z)) < 5, `${map}：界內 (${x}, ${z}) 是山坡，高 ${height(x, z).toFixed(1)}`);
  for (const id of ids) for (const budget of BUDGETS) { const w = createBattle(fieldScenario(id, id === 'qin' ? 'wei' : 'qin', map, { budget })); const n = w.men.filter(m => wood(m.x, m.z) > .05).length; assert.strictEqual(n, 0, `${map}：${id} ${budget} 金開局有 ${n} 人站在樹林裡`); } }
setMap('maling'); assert.strictEqual(wood(0, 0), 0, '馬陵不套用樹林效果');

/* 只放一隊，從 (x, z) 走 dist 公尺，量平均速度 */
const lone = (type, n, x, z) => { const mk = (side, t, x, z) => ({ side, units: [{ type: t, name: '甲', n: side ? 1 : n, files: 8, dx: x, z, face: 0, state: 'wei' }] });
  const w = createBattle({ field: true, map: 'plain', names: ['', ''], states: ['wei', 'qin'], bounds: fieldScenario('qin', 'wei', 'plain').bounds, armies: [mk(0, type, x, z), mk(1, 'ji', 0, -148)] }); return w; };
const [fx, fz, , frz] = WOODS.plain[0];
const pace = (type, n, x, z0, z1) => { const w = lone(type, n, x, z0), u = w.units[0]; orderMove(w, u, x, z1); let k = 0; while (u.goal && k++ < 120 / DT) { step(w); w.events.length = 0; } assert(!u.goal, `${TYPES[type].name}走不到目的地`); return Math.abs(z1 - z0) / w.t; };
const inWood = [fx, fz - frz * .6, fz + frz * .6], open = [-28, 60, 60 + frz * 1.2];
const ratio = (t, n) => pace(t, n, ...inWood) / pace(t, n, ...open), foot = ratio('ji', 40), horse = ratio('qi', 24), car = ratio('che', 6);
assert(foot > .75 && foot < .95, `步兵在林中應該只慢一點，實際是平地的 ${foot.toFixed(2)}`); assert(horse < .62 && horse > .35, `騎兵在林中應該明顯變慢，實際 ${horse.toFixed(2)}`); assert(car < .62 && car > .35, `戰車在林中應該明顯變慢，實際 ${car.toFixed(2)}`);

/* 同樣一輪箭，林中的隊伍死傷要明顯少，但不是全擋 */
const volley = inside => { let lost = 0; for (let k = 0; k < 6; k++) { seed = 100 + k; const x = inside ? fx : -28, z = inside ? fz : 75, u = (side, type, n, x, z) => ({ side, units: [{ type, name: '甲', n, files: 10, dx: x, z, face: 0, state: 'wei' }] });
  const w = createBattle({ field: true, map: 'plain', names: ['', ''], states: ['wei', 'qin'], bounds: fieldScenario('qin', 'wei', 'plain').bounds, armies: [u(0, 'ji', 80, x, z), u(1, 'nu', 80, x + 36, z)] }), hp = () => w.units[0].men.reduce((s, m) => s + m.hp, 0), a = hp();
  for (let i = 0; i < 20 / DT; i++) { step(w); w.events.length = 0; } lost += a - hp(); } return lost; };
const cover = volley(true) / volley(false); assert(cover > .35 && cover < .75, `林中受的箭傷應該是平地的四到七成，實際 ${cover.toFixed(2)}`);

/* 衝鋒：林中加成打折，而且不再必中 */
assert(GROVE.charge > 0 && GROVE.charge < 1); { const { woodCharge } = S; assert.strictEqual(woodCharge(2.4, 0), 2.4); assert(woodCharge(2.4, 1) < 1.8 && woodCharge(2.4, 1) >= 1); }
console.log(`terrain ok（林中速度：步兵 ${foot.toFixed(2)}、騎兵 ${horse.toFixed(2)}、戰車 ${car.toFixed(2)}；箭傷 ${cover.toFixed(2)}）`);
