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

{ /* 將軍隊的親衛：生命、防、甲都明顯高於一般騎兵 */
  const w = createBattle(fieldScenario('wei', 'qin', 'plain')), g = w.units.find(general), Q = TYPES.qi;
  assert(g.men.every(m => m.hp >= Q.hp * 1.4), '將軍隊的親衛應該比一般騎兵耐打（生命至少一點四倍）');
  assert(g.T.def >= Q.def + 12, `親衛的防應該明顯高於一般騎兵（${g.T.def} 對 ${Q.def}）`); assert(g.T.armor >= .3, `親衛的甲太薄（${g.T.armor}）`); }

{ /* 兵種：多了刀兵與盾兵；武卒只留一種，用馬陵那組數值，是魏國的特色兵 */
  const S = require('../sim.js'), W = TYPES.wuzu;
  assert(TYPES.dao && TYPES.dun, '缺少刀兵或盾兵'); assert(!TYPES.wunu, '帶弩的武卒應該拿掉，只留一種武卒'); assert.strictEqual(S.STATES.wei.elite, 'wuzu');
  assert.deepStrictEqual([W.hp, W.atk, W.def, W.armor, W.dmg], [125, 38, 43, .38, 38], '武卒應沿用馬陵的數值');
  const army = createBattle(fieldScenario('qin', 'wei', 'plain')).units.filter(u => u.side === 0).map(u => u.type);
  assert(army.includes('dao') && army.includes('dun') && army.includes('ji'), '自由會戰的預設編制裡應該有戟兵、刀兵、盾兵：' + army);

  /* 相剋：騎馬剋持刀步兵和弓弩兵；槍矛步兵剋騎馬、正面架得住衝鋒、觸及長；持刀步兵剋槍矛步兵、觸及短 */
  const { edge, chargeOf } = S, T = TYPES;
  for (const c of ['qi', 'beidi', 'qishe', 'che']) { assert(edge(T[c], T.dao) >= 1.25 && edge(T[c], T.dun) >= 1.25, c + ' 對持刀步兵沒有加成'); assert(edge(T[c], T.nu) >= 1.25 && edge(T[c], T.jinnu) >= 1.25, c + ' 對弓弩兵沒有加成'); assert.strictEqual(edge(T[c], T.ji), 1, c + ' 對槍矛步兵不該有加成'); }
  for (const p of ['ji', 'wuzu']) { assert(edge(T[p], T.qi) >= 1.5 && edge(T[p], T.che) >= 1.5, p + ' 對騎馬沒有加成'); assert.strictEqual(edge(T[p], T.dao), 1); assert(T[p].reach >= 2.5, p + ' 的觸及應該長'); }
  for (const b of ['dao', 'dun', 'jiji', 'ruishi', 'xijia']) { assert(edge(T[b], T.ji) >= 1.25 && edge(T[b], T.wuzu) >= 1.25, b + ' 對槍矛步兵沒有加成'); assert.strictEqual(edge(T[b], T.qi), 1); assert(T[b].reach <= 2.1, b + ' 的觸及應該短'); }
  assert(chargeOf(T.beidi, T.ji, 0) < chargeOf(T.beidi, T.dao, 0) * .6, '槍矛步兵正面應該架得住衝鋒'); assert.strictEqual(chargeOf(T.beidi, T.ji, 2), T.beidi.charge, '從背後衝槍矛步兵，衝鋒不該打折');

  /* 實際對打也要看得出來：同樣四十騎，打刀兵要比打戟兵剩得多；刀兵對戟兵要贏 */
  const duel = (a, na, b, nb, sd) => { seed = sd; const unit = (type, n, z, face) => ({ type, name: type, n, files: 10, dx: 0, z, face, state: 'qin' });
    const w = createBattle({ field: true, map: 'plain', names: ['甲', '乙'], states: ['qin', 'wei'], bounds: { x0: -84, x1: 84, z0: -104, z1: 104 }, armies: [{ side: 0, units: [unit(a, na, 18, -Math.PI / 2)] }, { side: 1, units: [unit(b, nb, -18, Math.PI / 2)] }] });
    for (const u of w.units) u.cmd = false; S.orderAttack(w, w.units[0], w.units[1]); S.orderAttack(w, w.units[1], w.units[0]);
    let n = 0; while (!w.over && n++ < 600 / DT) { step(w); w.events.length = 0; } return [w.units[0].men.length / na, w.units[1].men.length / nb, w.over]; };
  let vsBlade = 0, vsPole = 0, daoWins = 0; for (let k = 1; k <= 6; k++) { vsBlade += duel('qi', 40, 'dao', 80, k)[0]; vsPole += duel('qi', 40, 'ji', 80, k)[0]; if (duel('dao', 80, 'ji', 80, k)[2] === 'win') daoWins++; }
  let cavBeatsBow = 0; for (let k = 1; k <= 6; k++) if (duel('qi', 40, 'nu', 80, k)[2] === 'win') cavBeatsBow++; assert(cavBeatsBow >= 5, `騎兵近身打弩兵六場只贏 ${cavBeatsBow} 場`);
  assert(vsBlade > vsPole + .6, `騎兵打刀兵應該比打戟兵輕鬆得多（六場存活合計 ${vsBlade.toFixed(2)} 對 ${vsPole.toFixed(2)}）`); assert(daoWins >= 5, `刀兵對戟兵六場只贏 ${daoWins} 場`); }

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

{ /* 收尾：只剩一點殘兵、對方還有大軍時，殘部會自己崩潰，不必滿場追；雙方都殘時不套用 */
  const last = foes => { seed = 9; const w = createBattle(fieldScenario('qin', 'wei', 'plain')), mine = w.units.find(u => u.side === 1 && u.type === 'che');
    for (const u of w.units) if (u.side ? u !== mine : !foes && !u.general) { for (const m of u.men) m.gone = true; } for (const m of mine.men.slice(6)) m.gone = true; for (const u of w.units) u.cmd = false;
    for (let i = 0; i < 40 / DT; i++) { step(w); w.events.length = 0; } return mine; };
  const lost = last(true); assert(lost.rout || !lost.men.length, '六輛戰車面對整支敵軍，四十秒後應該崩潰'); assert(!last(false).rout, '雙方都只剩殘部時不該自動崩潰'); }

{ /* 節奏：固定亂數下電腦互打三場取平均，不能太快打完，也不能拖到打不完（單看一場起伏太大） */
  let sum = 0; for (const sd of [20, 21, 22]) { seed = sd; const w = createBattle(fieldScenario('wei', 'qin', 'plain')); for (const u of w.units) u.cmd = true;
    let n = 0; while (!w.over && n++ < 20 * 60 / DT) { step(w); w.events.length = 0; } assert(w.over, '打了二十分鐘還沒分出勝負'); sum += w.t; }
  const avg = sum / 3; assert(avg > 170, `一場會戰平均 ${Math.round(avg)} 秒就打完，節奏太快`); assert(avg < 480, `一場會戰平均拖了 ${Math.round(avg)} 秒，太慢`); }

console.log('morale ok');
