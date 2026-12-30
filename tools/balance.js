/* 量七國強弱：電腦互打，每兩國左右各打幾場，分四個行程同時跑。輸出勝率、平均剩餘兵力差（百分點，比勝率穩定）和對每一國的勝場。
   用法：node tools/balance.js [每組場數=1] [地圖=plain] [軍費=1500] [只看某國]。1 是 42 場，約兩分鐘。
   要試數值，用環境變數 X 套用，不必改檔：X='{"cost":{"wuzu":220},"type":{"jinnu":{"bolt":58}}}' node tools/balance.js */
const { fork } = require('child_process'), ST = ['qin','chu','qi','yan','zhao','wei','han'];
if (process.send) { process.on('message', ({ jobs, map, budget }) => { const S = require('../sim.js'); const X = JSON.parse(process.env.X || '{}'); for (const t in X.cost || {}) S.COST[t][0] = X.cost[t]; for (const t in X.type || {}) Object.assign(S.TYPES[t], X.type[t]); for (const t in X.state || {}) Object.assign(S.STATES[t], X.state[t]); for (const t in X.pace || {}) S.PACE[t] = X.pace[t]; const out = [], pw = (w, s) => w.men.reduce((k, m) => k + (m.u.side === s && !m.u.rout ? m.hp : 0), 0);
  for (const [a, b, k] of jobs) { let seed = 1 + a * 700 + b * 90 + k * 7919; Math.random = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
    const w = S.createBattle(S.fieldScenario(ST[a], ST[b], map, { budget })); for (const u of w.units) u.cmd = true; const p = [pw(w, 0), pw(w, 1)]; let n = 0;
    while (!w.over && n++ < 900 / S.DT) { S.step(w); w.events.length = 0; }
    out.push([a, b, w.over === 'win' ? 1 : w.over === 'lose' ? 0 : .5, pw(w, 0) / p[0] - pw(w, 1) / p[1], w.t]); }
  process.send(out, () => process.exit(0)); }); return; }
const [N = 1, map = 'plain', budget = 1500, only] = process.argv.slice(2), jobs = []; for (let k = 0; k < +N; k++) for (let a = 0; a < 7; a++) for (let b = 0; b < 7; b++) if (a !== b && (!only || ST[a] === only || ST[b] === only)) jobs.push([a, b, k]);
const P = 4, t0 = Date.now(); Promise.all([...Array(P).keys()].map(i => new Promise(r => { const c = fork(__filename); c.on('message', r); c.send({ map, budget: +budget, jobs: jobs.filter((_, j) => j % P === i) }); }))).then(R => { const r = R.flat();
  const W = ST.map(() => ST.map(() => [0, 0])), T = ST.map(() => [0, 0, 0]); for (const [a, b, x, m] of r) { W[a][b][0] += x; W[a][b][1]++; W[b][a][0] += 1 - x; W[b][a][1]++; T[a][0] += x; T[a][1] += m; T[a][2]++; T[b][0] += 1 - x; T[b][1] -= m; T[b][2]++; }
  const t = r.map(x => x[4]).sort((x, y) => x - y); console.log(`${map} ${budget} ${r.length} 場 ${((Date.now() - t0) / 1000).toFixed(0)}s 時長中位 ${t[t.length >> 1].toFixed(0)}  左方勝 ${(r.reduce((s, x) => s + x[2], 0) / r.length * 100).toFixed(0)}%`);
  ST.forEach((s, i) => (!only || s === only) && console.log(`${s.padEnd(5)} 勝率 ${(T[i][0] / T[i][2] * 100).toFixed(0).padStart(3)}% 差 ${(T[i][1] / T[i][2] * 100).toFixed(0).padStart(4)}  對 ${ST.map((q, j) => j === i ? '' : `${q}:${W[i][j][0]}/${W[i][j][1]}`).join(' ')}`)); });
