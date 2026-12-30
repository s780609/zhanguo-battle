/* 從網頁版的規則（sim.js、models.js、scenery.js）產生對照資料，給 Unity 版的測試比對。用法：node tools/golden.js */
const fs = require('fs'), path = require('path'), vm = require('vm'), root = path.join(__dirname, '..');
let seed = 1; Math.random = () => (seed = seed * 16807 % 2147483647) / 2147483647;
const exact = {}; for (const f of ['sin', 'cos', 'exp', 'atan2']) { exact[f] = Math[f]; Math[f] = (...a) => Math.fround(exact[f](...a)); }      // 和 M.cs 一樣捨入到 float，兩邊才會一步不差
const S = require('../sim.js'), out = { armies: [], heights: [], battles: [], meshes: {} }, r = v => +v.toFixed(6);
const ids = Object.keys(S.STATES);
for (const id of ids) for (const b of S.BUDGETS) { const p = S.autoPicks(id, b), a = S.fieldScenario(id, id === 'qin' ? 'chu' : 'qin', 'plain', { budget: b }).armies[0]; out.armies.push({ id, budget: b, picks: Object.fromEntries(Object.entries(p).filter(e => e[1])), units: a.units.map(u => [u.type, u.name, u.n, u.files, r(u.dx), r(u.z)]) }); }
for (const map of ['maling', 'plain', 'pass', 'river']) { S.setMap(map); for (let i = 0; i < 60; i++) { const x = Math.sin(i * 7.1) * 180, z = Math.cos(i * 3.7) * 200; out.heights.push([map, r(x), r(z), r(S.height(r(x), r(z))), r(S.wood(r(x), r(z)))]); } }
const run = (name, sc, spring) => { seed = 20260101; const w = S.createBattle(sc), marks = []; while (!w.over && w.tick < 30 * 900) { S.step(w); if (spring && w.tick === spring) S.spring(w, true); w.events.length = 0;
  if ([1, 30, 150, 300, 600, 1800, 3000, 4500, 6000].includes(w.tick)) marks.push({ tick: w.tick, seed, units: w.units.map(u => [r(u.cx), r(u.cz), u.men.length]) }); }
  out.battles.push({ name, marks, won: w.over === 'win', seconds: Math.round(w.t), kills: w.log.kills, shots: w.log.shots }); };
const both = (a, b, map) => { const sc = S.fieldScenario(a, b, map); return sc; };
run('maling', S.MALING, 900); run('wei-qin-plain', both('wei', 'qin', 'plain')); run('zhao-chu-river', both('zhao', 'chu', 'river')); run('yan-han-pass', both('yan', 'han', 'pass'));
Object.assign(Math, exact);
/* 模型：頂點數、範圍、座標與顏色的總和 */
const ctx = { THREE: require('./node_modules/three'), console, Math, document: {} }; vm.createContext(ctx);
vm.runInContext(['models.js', 'scenery.js'].map(f => fs.readFileSync(path.join(root, f), 'utf8')).join('\n') + '\nthis.X = { PAL, soldierGeo, pineGeo, leafGeo, rockGeo, grassGeo, flowerGeo, hillsGeo, skyGeo };', ctx);
const sum = g => { const a = n => g.attributes[n] ? Array.from(g.attributes[n].array) : [], p = a('position'), c = a('color'), j = a('aJ'), t = a('aPart'), s = (v, k, m) => { let q = 0; for (let i = k; i < v.length; i += m) q += v[i] * (1 + (i / m | 0) % 7); return +q.toFixed(2); };
  return { n: p.length / 3, p: [0, 1, 2].map(k => s(p, k, 3)), c: [0, 1, 2].map(k => s(c, k, 3)), j: [0, 1, 2, 3].map(k => s(j, k, 4)), part: s(t, 0, 1) }; };
const X = ctx.X; for (const st of ids) for (const t of [...S.roster(st), 'lead']) out.meshes[`${t}-${st}`] = sum(X.soldierGeo(t === 'lead' ? 'qi' : t, st, t === 'lead'));
for (let v = 0; v < 3; v++) { out.meshes['pine' + v] = sum(X.pineGeo(v)); out.meshes['rock' + v] = sum(X.rockGeo(v)); } for (let v = 0; v < 2; v++) out.meshes['leaf' + v] = sum(X.leafGeo(v));
out.meshes.grass = sum(X.grassGeo()); out.meshes.flower = sum(X.flowerGeo()); out.meshes.hills = sum(X.hillsGeo(0x94845f, 5)); out.meshes.sky = sum(X.skyGeo(0x6f9fc4, 0xb9cdd2));
fs.writeFileSync(path.join(root, 'Tests/Core.Tests/golden.json'), JSON.stringify(out)); console.log(out.battles.map(b => `${b.name} ${b.won} ${b.seconds} ${b.kills}`).join('\n'), Object.keys(out.meshes).length);
