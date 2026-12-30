/* 逐一產生所有模型，檢查三角形預算與必要的頂點屬性。需要先在 tools/ 下 npm install */
const assert = require('assert'), fs = require('fs'), path = require('path');
const THREE = require('three'), { TYPES, STATES } = require('../sim.js');
const NAMES = ['PAL', 'PART', 'MODEL_BUDGET', 'soldierGeo', 'pineGeo', 'leafGeo', 'rockGeo', 'grassGeo', 'flowerGeo', 'skyGeo', 'hillsGeo'];
const src = ['models.js', 'scenery.js'].filter(f => fs.existsSync(path.join(__dirname, '..', f))).map(f => fs.readFileSync(path.join(__dirname, '..', f), 'utf8')).join('\n');
const G = new Function('THREE', src + '\nreturn {' + NAMES.map(n => `${n}: typeof ${n} === 'undefined' ? undefined : ${n}`).join(',') + '}')(THREE);
const tris = g => g.attributes.position.count / 3;
const minY = g => { const p = g.attributes.position; let m = 1e9; for (let i = 0; i < p.count; i++) m = Math.min(m, p.getY(i)); return m; };
const maxY = g => { const p = g.attributes.position; let m = -1e9; for (let i = 0; i < p.count; i++) m = Math.max(m, p.getY(i)); return m; };
const parts = g => new Set(g.attributes.aPart.array);
const BUDGET = G.MODEL_BUDGET || { foot: 700, horse: 1300, che: 4000 };
const cls = t => TYPES[t].big ? 'che' : TYPES[t].cav ? 'horse' : 'foot';
const seen = {};
for (const type of Object.keys(TYPES)) for (const state of Object.keys(STATES)) for (const lead of [false, true]) {
  if (lead && type !== 'qi') continue;                       // 主將一律是騎兵隊的領頭
  const id = `${type}/${state}${lead ? '/主將' : ''}`, g = G.soldierGeo(type, state, lead), n = tris(g), c = cls(type);
  assert(n <= BUDGET[c], `${id} 有 ${n} 個三角形，超過 ${c} 的上限 ${BUDGET[c]}`);
  for (const a of ['position', 'normal', 'color', 'aPart']) assert(g.attributes[a], `${id} 缺少 ${a}`);
  assert(minY(g) >= -.06, `${id} 最低點 ${minY(g).toFixed(3)} 低於地面`);
  for (const v of g.attributes.position.array) assert(Number.isFinite(v), `${id} 有不是數字的座標`);
  if (c === 'foot') {                                         // 步兵是新的人形：有小腿、另一隻手，面數明顯比舊的方塊人多
    assert(n >= 380, `${id} 只有 ${n} 個三角形，看起來還是舊模型`);
    const P = parts(g); for (const k of ['shinL', 'shinR']) assert(P.has(G.PART[k]), `${id} 沒有零件 ${k}`);
    assert(g.attributes.aJ, `${id} 缺少關節屬性 aJ`);
  }
  if (c === 'horse') { assert(n >= 700, `${id} 只有 ${n} 個三角形，馬還是舊的方塊馬`); const P = parts(g); for (const k of ['shinA', 'shinB', 'neck']) assert(P.has(G.PART[k]), `${id} 沒有零件 ${k}`); }
  if (c === 'che') { assert(n >= 2800, `${id} 只有 ${n} 個三角形，戰車還是舊的`); assert(parts(g).has(G.PART.shinA), `${id} 的馬沒有小腿零件`); }
  (seen[c] ||= []).push(n); seen[id] = g;
}
for (const st of Object.keys(STATES)) assert(parts(seen[`qi/${st}/主將`]).has(G.PART.armChop) && !parts(seen[`qi/${st}`]).has(G.PART.armChop) && tris(seen[`qi/${st}/主將`]) > tris(seen[`qi/${st}`]), `${st} 的主將看起來和一般騎兵一樣`);
/* 戰場景物 */
for (const [name, n] of [['pineGeo', 3], ['leafGeo', 2], ['rockGeo', 3], ['grassGeo', 1], ['flowerGeo', 1]]) {
  assert(typeof G[name] === 'function', `缺少 ${name}()`);
  for (let v = 0; v < n; v++) { const g = G[name](v); assert(g.attributes.color && g.attributes.normal && tris(g) > 0, `${name}(${v}) 不完整`); assert(minY(g) > -.6, `${name}(${v}) 埋太深`); }
}
assert(new Set([0, 1, 2].map(v => G.pineGeo(v).attributes.position.count)).size > 1, '三種松樹的形狀都一樣');
assert(typeof G.skyGeo === 'function' && G.skyGeo(0x6f9fc4, 0xcfd8cf).attributes.color, '缺少 skyGeo(top, horizon)');
assert(typeof G.hillsGeo === 'function' && tris(G.hillsGeo(0x8fa3a6, 3)) > 20, '缺少 hillsGeo(color, seed)');
assert(tris(G.grassGeo()) <= 8, '草叢一叢超過 8 個三角形，上萬叢會太重');
module.exports = { G, THREE, tris, minY, maxY, parts, seen, TYPES, STATES };
if (require.main === module) {
  const extra = path.join(__dirname, 'check-models-extra.js'); if (fs.existsSync(extra)) require(extra);
  for (const c of ['foot', 'horse', 'che']) console.log(`${c}: ${Math.min(...seen[c])}–${Math.max(...seen[c])} 個三角形（上限 ${BUDGET[c]}）`);
  console.log('models ok');
}
