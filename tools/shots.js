/* 用無頭瀏覽器開遊戲、截固定畫面、順便跑幾項檢查。只給開發用。
   用法：node tools/shots.js [名稱...]，不給名稱就全部跑。圖片寫到 tools/out/。
   超過三張會自動分組同時跑；組數用環境變數 JOBS 指定（預設是核心數減一，最多三組）。
   需要 Playwright 與 Chromium；three.min.js 從 tools/node_modules 提供，不連 CDN。 */
const { chromium } = require('playwright'), http = require('http'), fs = require('fs'), path = require('path'), assert = require('assert');
const os = require('os'), { spawn } = require('child_process');
let PORT = 0;                                                          // 開伺服器時由系統配一個空的埠，好幾組可以同時跑
const ROOT = path.join(__dirname, '..'), OUT = path.join(__dirname, 'out'), SCALE = +process.env.SCALE || 1;
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8' };
const STATES = ['qin', 'chu', 'qi', 'yan', 'zhao', 'wei', 'han'];

let page, errors;
const g = (fn, arg) => page.evaluate(fn, arg);
const frames = n => g(n => new Promise(r => { const f = () => --n < 0 ? r() : requestAnimationFrame(f); f(); }), n);
const idle = async () => { await page.waitForFunction(() => !window.__game.busy, null, { timeout: 120000 }); await frames(3); };
const btn = i => page.click(`#btns button[data-i="${i}"]`);
async function field(a = 'wei', b = 'qin', map = 'plain') {          // 進自由會戰的佈陣畫面
  await btn(0); await page.click(`#pa button[data-k="${a}"]`); await page.click(`#pb button[data-k="${b}"]`); await page.click(`#pm button[data-k="${map}"]`); await frames(3);
}
const begin = async () => { await btn(0); await idle(); };
const look = (o) => g(o => { const G = window.__game, u = G.w.units[o.unit ?? 0]; Object.assign(G.C, { x: u.cx, z: u.cz, tilt: 0 }, o.cam); }, o);
async function zoomIn() {                                             // 滾輪拉到底
  const v = page.viewportSize(); await page.mouse.move(v.width / 2, v.height / 2);
  for (let i = 0; i < 40; i++) { await page.mouse.wheel(0, -120); } await frames(3);
}
async function fight() {                                              // 全軍出擊，直接推進模擬到雙方都有傷亡，鏡頭移到交戰處
  await page.click('#main');
  const where = await g(() => { const w = window.__game.w; let n = 0; while (!(w.log.kills[0] > 3 && w.log.kills[1] > 3) && n++ < 6000 && !w.over) step(w);
    const hot = w.men.filter(m => m.swing > 0 && !m.dead && !m.u.T.range), c = hot.length ? hot : w.men; return { x: c.reduce((t, m) => t + m.x, 0) / c.length, z: c.reduce((t, m) => t + m.z, 0) / c.length, kills: w.log.kills }; });
  assert(where.kills[0] > 0 && where.kills[1] > 0, '打不起來：' + JSON.stringify(where.kills));
  await g(p => Object.assign(window.__game.C, { x: p.x, z: p.z, d: 17, yaw: .6, tilt: 0 }), where); await frames(4);
}
const info = () => g(() => { const r = window.__game.R.info.render; return { tris: r.triangles, calls: r.calls, d: window.__game.C.d }; });

const SHOTS = {
  menu: async () => {},
  field: async () => { await field(); await begin(); },
  squad: async () => { await field(); await begin(); await look({ unit: 2, cam: { d: 24, yaw: 2.6 } }); await frames(3); },
  close: async () => { await field(); await begin(); await look({ unit: 2, cam: { d: 30, yaw: 2.6 } }); await frames(2); await zoomIn(); },
  melee: async () => { await field(); await begin(); await fight(); },
  pass: async () => { await field('chu', 'han', 'pass'); await begin(); },
  river: async () => { await field('qi', 'yan', 'river'); await begin(); await look({ unit: 0, cam: { x: 20, z: 0, d: 70, yaw: .5 } }); await frames(3); },
  maling: async () => { await btn(1); await btn(0); await idle(); },
  border: async () => { await field(); await begin(); await g(() => Object.assign(window.__game.C, { x: 106, z: 124, d: 60, yaw: 2.3, tilt: 0 })); await frames(4); },
  portrait: { size: [390, 844], run: async () => { await field(); await begin(); await look({ unit: 2, cam: { d: 30, yaw: 2.6 } }); await frames(2); await zoomIn(); } },
};
/* 自由會戰的選兵：清空、買到沒錢、退一隊改買別的、回佈陣畫面、換軍費、開戰 */
const own = () => g(() => window.__game.w.units.filter(u => u.side === 0 && !u.general).map(u => u.type).sort().join());
const tap = async (t, d, max = 12) => { const sel = `#ar button[data-t="${t}"][data-d="${d}"]:not(:disabled)`; let n = 0;
  if (max === 1) { await page.click(sel); n = 1; } else n = await g(([sel, max]) => { let n = 0, b; while (n < max && (b = document.querySelector(sel))) { b.click(); n++; } return n; }, [sel, max]);      // 連按在頁面裡一次按完，不必每下都等畫面重畫
  await frames(2); return n; };
const fits = async () => { const r = await page.evaluate(() => { const b = document.querySelector('#panel>div').getBoundingClientRect(); return [b.top, b.bottom, innerHeight]; }); assert(r[0] >= 0 && r[1] <= r[2] + 1, '畫面裝不下，內容被切掉：' + r.map(Math.round)); };
SHOTS.army = async () => {
  await field('qin', 'wei'); const auto = await own(); assert.strictEqual(auto.split(',').length, 10, '預設編制應該是十隊：' + auto);
  await btn(1); await frames(2); assert(await page.isVisible('#army'), '按「編制部隊」沒有進到編制畫面'); assert(!(await page.isVisible('#setup')));
  for (const t of ['ji', 'dao', 'dun', 'nu', 'qi', 'che', 'ruishi']) await tap(t, -1); assert.strictEqual(await own(), '', '全部減掉後應該只剩主將隊'); assert((await page.textContent('#am')).includes('1,500'), '清空後應該剩 1,500 金：' + await page.textContent('#am'));
  assert.strictEqual(await tap('che', 1), 6, '1,500 金應該剛好買六隊戰車'); assert.strictEqual(await own(), 'che,che,che,che,che,che'); assert.strictEqual(await page.$('#ar button[data-d="1"]:not(:disabled)'), null, '錢花完了，所有加號都該停用');
  await tap('che', -1, 1); assert.strictEqual(await tap('ji', 1), 2, '退一隊戰車的 250 金應該能買兩隊戟兵'); assert.strictEqual(await own(), 'che,che,che,che,che,ji,ji');
  assert.strictEqual(await page.$('#ar button[data-t="wuzu"]'), null, '秦軍不該能選魏國的武卒'); await fits();
  await btn(0); await frames(2); assert(await page.isVisible('#setup'), '按「完成」應該回到佈陣畫面'); assert.strictEqual(await own(), 'che,che,che,che,che,ji,ji', '回佈陣畫面後編制不該變'); assert(/戰車\s*5/.test(await page.textContent('#tg')), '佈陣畫面要列出我的編制：' + await page.textContent('#tg'));
  await page.click('#pg button[data-k="1800"]'); await frames(2); assert.strictEqual(await own(), 'che,che,che,che,che,ji,ji', '加軍費不該動到我的編制');
  await page.click('#pg button[data-k="1000"]'); await frames(2); assert.strictEqual(await own(), await g(() => Object.entries(autoPicks('qin', 1000)).flatMap(([t, n]) => Array(n).fill(t)).sort().join()), '軍費降到 1,000 金裝不下原編制，應該回到預設編制');
  await page.click('#pg button[data-k="1500"]'); await btn(1); await tap('nu', -1); await tap('che', -1); await tap('nu', 1, 2); await frames(2);
};
SHOTS['army-portrait'] = { size: [390, 844], run: async () => { await field('chu', 'qin'); await fits(); await btn(1); await frames(2); await fits(); assert((await page.textContent('#am')).includes('後戟'), '楚軍要說明多一隊不花錢的後戟'); await btn(1); await frames(2); await btn(0); await begin(); assert.strictEqual(await page.locator('#cards .card').count(), 12, '楚軍十隊加後戟加主將應該有十二張隊伍卡');
  const cut = await page.evaluate(() => [...document.querySelectorAll('#cards .card')].filter(c => c.scrollWidth > c.clientWidth + 1).map(c => c.children[1].textContent)); assert.strictEqual(cut.length, 0, '手機上隊伍卡的字被擠出去了：' + cut); } };
for (const s of STATES) SHOTS['setup-' + s] = async () => { await field(s, s === 'qin' ? 'wei' : 'qin'); };
/* 模型排排站：lineup-<國>[-<姿勢>[-<foot|horse>[-<front|side|back>]]]，用 tools/lineup.html，不進遊戲 */
const lineup = n => { const [, state, pose = 'idle', set = 'foot', view = 'front'] = n.split('-'); return { url: `tools/lineup.html?state=${state}&pose=${pose}&set=${set}&view=${view}`, size: [1600, 520], run: async () => {} }; };
/* 姿勢檢查：待機、戒備、蓄力、出手、走路五張排排站必須兩兩不同，否則動作著色器沒有作用 */
SHOTS.poses = { url: 'tools/lineup.html?state=wei', size: [1600, 520], run: async () => {
  const shots = {}; for (const set of ['foot', 'horse']) for (const pose of ['idle', 'guard', 'wind', 'strike', 'walk']) { await page.goto(`http://localhost:${PORT}/tools/lineup.html?state=wei&pose=${pose}&set=${set}`); await page.waitForFunction(() => window.__ready); shots[set + pose] = await page.screenshot(); }
  const k = Object.keys(shots); for (let i = 0; i < k.length; i++) for (let j = i + 1; j < k.length; j++) assert(!shots[k[i]].equals(shots[k[j]]), `姿勢 ${k[i]} 和 ${k[j]} 畫出來一模一樣`);
} };
/* 戰鬥中切換畫質：戰況不能重置、選取要留著、陰影要真的關掉 */
SHOTS.quality = async () => {
  await field(); await begin(); await page.click('.card[data-i="0"]'); await page.click('#pause'); await frames(2);
  const snap = () => g(() => { const G = window.__game; window.__w0 ??= G.w; return { same: window.__w0 === G.w, t: G.w.t, sel: document.querySelector('.card[data-i="0"]').getAttribute('aria-pressed'), shadow: G.R.shadowMap.enabled, grass: G.env.userData.grassMesh.count, text: document.getElementById('qual').textContent }; });
  await g(() => { const w = window.__game.w; for (let i = 0; i < 90; i++) step(w); }); const a = await snap(); assert.strictEqual(a.text, '畫質：高'); assert.strictEqual(a.shadow, true, '高畫質應該開陰影');
  await page.click('#qual'); await frames(3); const b = await snap();
  assert.strictEqual(b.text, '畫質：低'); assert(b.same && b.t === a.t, '切換畫質把戰況重置了'); assert.strictEqual(b.sel, 'true', '切換畫質後選取的部隊不見了'); assert.strictEqual(b.shadow, false, '低畫質應該關陰影'); assert(b.grass * 4 <= a.grass + 4, `低畫質草叢應為四分之一：${a.grass} → ${b.grass}`);
  assert.strictEqual(await g(() => localStorage.getItem('zhanguo.quality')), 'low', '畫質沒有存到本機');
  await page.click('#qual'); await frames(3); const c = await snap(); assert(c.shadow && c.grass === a.grass, '切回高畫質沒有恢復');
};
SHOTS['quality-touch'] = { touch: true, run: async () => { const q = await g(() => document.getElementById('qual').textContent); assert.strictEqual(q, '畫質：低', '觸控裝置預設應該是低畫質'); } };
/* 審閱後補的四項檢查 */
SHOTS['fix-pick'] = async () => {                                       // 拉到最近，點士兵的頭也要選得到
  await field(); await begin(); let at = null;
  const find = i => g(i => { const G = window.__game, v = new THREE.Vector3(), scr = (m, y) => { v.set(m.x, m.h + y, m.z).project(G.cam); return v.z > 1 ? null : [(v.x + 1) / 2 * innerWidth, (1 - v.y) / 2 * innerHeight]; };
    const chests = G.w.men.map(m => scr(m, 1.1)).filter(Boolean); let best = null;      // 找一個頭頂附近 40 像素內沒有任何人胸口的士兵，舊的判定一定點不到
    for (const m of G.w.units[i].men) { const p = scr(m, 1.95); if (!p || p[0] < 40 || p[0] > innerWidth - 40 || p[1] < 90 || p[1] > innerHeight - 170) continue; if (chests.some(c => Math.hypot(c[0] - p[0], c[1] - p[1]) < 40)) continue; best = { x: p[0], y: p[1] }; break; } return best; }, i);
  for (const [i, yaw] of [[0, 2.6], [2, 2.6], [0, .4], [3, 2.6], [1, .4], [3, .4]]) { await look({ unit: i, cam: { d: 6, yaw } }); await frames(3); if (at = await find(i)) break; }      // 編制會變，多試幾隊、幾個角度找目標
  assert(at, '畫面上找不到士兵'); await g(() => window.__game.S.clear()); await page.mouse.click(at.x, at.y); await frames(2);
  assert.strictEqual(await g(() => window.__game.S.size), 1, `距離 6 時點士兵的頭 (${at.x | 0}, ${at.y | 0}) 選不到部隊`);
};
SHOTS['fix-shadow'] = async () => {                                     // 平移鏡頭時，同一個世界座標落在陰影貼圖的小數位置不能變，否則影子邊緣會爬動
  await field(); await begin(); const fr = [];
  for (const dx of [0, .37, 1.13, 2.71, 4.05, 7.9]) { await look({ unit: 2, cam: { d: 12, yaw: 2.6 } }); await g(dx => { window.__game.C.x += dx; window.__game.C.z += dx * .6; }, dx); await frames(3);
    fr.push(await g(() => { const c = window.__game.sun.shadow.camera, v = new THREE.Vector3(3, 0, 5).project(c), f = n => { const t = (n * .5 + .5) * 2048; return t - Math.floor(t); }; return [f(v.x), f(v.y)]; })); }
  const wrap = d => Math.min(Math.abs(d), 1 - Math.abs(d)); for (const f of fr) assert(wrap(f[0] - fr[0][0]) < .02 && wrap(f[1] - fr[0][1]) < .02, '陰影貼圖沒有對齊貼圖格：' + JSON.stringify(fr.map(f => f.map(n => +n.toFixed(2)))));
};
SHOTS['fix-leak'] = async () => {                                       // 反覆換國家重建部隊，顯示卡上的幾何體數量不能一直漲
  await btn(0); const n = []; for (const k of ['qin', 'chu', 'qi', 'yan', 'zhao', 'wei', 'han', 'qin', 'chu', 'qi']) { await page.click(`#pa button[data-k="${k}"]`); await frames(3); n.push(await g(() => window.__game.R.info.memory.geometries)); }
  assert(n[9] <= n[2] + 6, '重建部隊後幾何體沒有釋放：' + n.join(' → '));
};
SHOTS['fix-aim'] = async () => {                                        // 放箭後過了一步才畫（兩倍速或低幀率常見），弩兵仍要維持舉弩
  await field('han', 'qin'); await begin(); await page.click('#main'); await page.click('#pause'); await frames(2);
  const ok = await g(() => new Promise(done => { const w = window.__game.w; let n = 0, man = null;
    while (!man && n++ < 6000) { step(w); man = w.men.find(m => m.u.T.range && !m.dead && m.swing > .85 && m.swing < .95 && !m.foe && !(m.aimT > w.t)); }
    if (!man) return done('找不到剛放箭的人'); requestAnimationFrame(() => requestAnimationFrame(() => done(man.aimT > w.t ? 'ok' : '放箭後一步才畫，沒有進入舉弩姿勢'))); }));
  assert.strictEqual(ok, 'ok');
};
/* 樹林走得進去：派一隊進林子，隊伍卡要顯示「林中」；全選時每個人腳下都要有圈（以前超過 700 人就不畫） */
SHOTS.woods = async () => {
  await field('wei', 'qin'); assert((await page.textContent('#tm')).includes('樹林'), '地圖說明沒有提到樹林'); await begin();
  const r = await g(() => { const G = window.__game, w = G.w, [x, z] = WOODS.plain[1], u = w.units[0]; for (const v of w.units) if (v.side) v.cmd = false; orderMove(w, u, x, z + 20); let n = 0; while (u.goal && n++ < 6000) { step(w); w.events.length = 0; } Object.assign(G.C, { x: u.cx, z: u.cz, d: 46, yaw: .5, tilt: 0 }); G.S.clear(); G.S.add(u); return wood(u.cx, u.cz); });
  assert(r > .9, '隊伍沒有走進樹林：' + r); await frames(4); assert((await page.textContent('.card[data-i="0"] small')).includes('林中'), '隊伍卡沒有顯示「林中」：' + await page.textContent('.card[data-i="0"] small'));
  await page.click('#all'); await frames(3); const [rings, men] = await g(() => { let k = 0; window.__game.scene.traverse(o => { if (o.isInstancedMesh && o.geometry.type === 'RingGeometry' && o.geometry.parameters.innerRadius === .72) k = o.count; }); return [k, window.__game.w.units.filter(u => u.side === 0 && !u.rout).reduce((s, u) => s + u.men.length, 0)]; });
  assert.strictEqual(rings, men, `全選 ${men} 人，只畫了 ${rings} 個圈`); await g(() => { const G = window.__game; G.S.clear(); G.S.add(G.w.units[0]); }); await frames(3);
};
const CHECKS = {};                                                    // 名稱 → 截圖後跑的檢查
const envInfo = () => g(() => window.__game.env.userData);
for (const n of ['field', 'pass', 'river', 'maling']) CHECKS[n] = async i => { const e = await envInfo(); assert(e.grass >= 1000, `戰場上只有 ${e.grass} 叢草`); assert(e.border >= 20, `戰場邊界沒有標出來（界樁 ${e.border}）`); assert(e.sky && e.hills, '沒有天空球或遠山'); assert(e.trees >= 4, `樹只有 ${e.trees} 種形狀`); assert(n === 'maling' || (e.wooded >= 150 && e.stray === 0), `界內的樹要全部長在樹林裡：林中 ${e.wooded} 棵，林外 ${e.stray} 棵`); assert(i.tris < 600000 * (e.shadows ? 2 : 1), `${i.tris} 個三角形，超過預算`); };
CHECKS.close = i => assert.strictEqual(i.d, 6, `滾輪拉到底，鏡頭距離應該是 6，實際是 ${i.d}`);
CHECKS.portrait = CHECKS.close;
module.exports = { SHOTS, CHECKS, g: (...a) => g(...a), frames, info, field, begin, look, zoomIn, fight, page: () => page };
const extra = path.join(__dirname, 'shots-extra.js'); if (fs.existsSync(extra)) require(extra);

(async () => {
  const names = process.argv.slice(2).length ? process.argv.slice(2) : Object.keys(SHOTS);
  for (const n of names) if (n.startsWith('lineup-')) SHOTS[n] = lineup(n); else assert(SHOTS[n], '沒有這個畫面：' + n);
  fs.mkdirSync(OUT, { recursive: true });
  const jobs = Math.min(names.length, +process.env.JOBS || Math.max(1, Math.min(3, os.cpus().length - 1)));
  if (jobs > 1 && names.length > 3) {                                  // 每張一個獨立的行程和瀏覽器，慢的先跑，誰有空誰接下一張
    const slow = ['poses', 'army', 'army-portrait', 'fix-leak', 'maling', 'fix-aim', 'fix-pick'], queue = [...names].sort((a, b) => slow.includes(b) - slow.includes(a)); let bad = 0;
    const one = n => new Promise(done => { const t0 = Date.now(), c = spawn(process.execPath, [__filename, n], { env: { ...process.env, JOBS: '1' }, stdio: ['ignore', 'pipe', 'inherit'] }); let out = '';
      c.stdout.on('data', d => out += d); c.on('close', code => { if (code !== 0) bad++; console.log(`${out.replace('shots ok\n', '').trimEnd() || 'FAIL ' + n + '  沒有輸出'}  [${((Date.now() - t0) / 1000).toFixed(0)} 秒]`); done(); }); });
    await Promise.all([...Array(jobs)].map(async () => { while (queue.length) await one(queue.shift()); })); if (bad) process.exit(1); return console.log(`shots ok（${names.length} 張，同時 ${jobs} 組）`);
  }
  const three = fs.readFileSync(path.join(__dirname, 'node_modules/three/build/three.min.js'));
  const srv = http.createServer((q, s) => { const f = path.join(ROOT, decodeURIComponent(q.url.split('?')[0])); fs.readFile(f, (e, d) => { s.writeHead(e ? 404 : 200, { 'content-type': MIME[path.extname(f)] || 'application/octet-stream' }); s.end(e ? '' : d); }); }).listen(0); await new Promise(r => srv.once('listening', r)); PORT = srv.address().port;
  const browser = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }); let bad = 0;
  for (const n of names) {
    const S = SHOTS[n], size = S.size || [1280, 800], run = S.run || S; errors = [];
    page = await browser.newPage({ viewport: { width: size[0], height: size[1] }, deviceScaleFactor: SCALE, hasTouch: !!S.touch, isMobile: !!S.touch });
    page.on('pageerror', e => errors.push(e.message)); page.on('console', m => { if (m.type() === 'error' && !/Failed to load resource/.test(m.text())) errors.push(m.text()); });
    await page.route(u => !u.href.startsWith('http://localhost'), r => r.abort());
    await page.route('**/three.min.js', r => r.fulfill({ body: three, contentType: 'text/javascript' }));
    const broke = new Promise((_, no) => page.once('pageerror', e => no(new Error('頁面載入時出錯：' + e.message)))); broke.catch(() => {});      // 載入就壞的話馬上失敗，不要等到逾時
    try {
      if (S.url) { await page.goto(`http://localhost:${PORT}/${S.url}`); await Promise.race([broke, page.waitForFunction(() => window.__ready, null, { timeout: 60000 })]); await run(); await page.screenshot({ path: path.join(OUT, n + '.png') }); assert(!errors.length, '頁面有錯誤：\n' + errors.join('\n')); console.log(`ok   ${n}`); await page.close(); continue; }
      await page.goto(`http://localhost:${PORT}/index.html?debug`); await Promise.race([broke, page.waitForFunction(() => window.__game && !document.getElementById('load'), null, { timeout: 60000 })]); await frames(3);
      await run(); await frames(2); const i = await info(); await page.screenshot({ path: path.join(OUT, n + '.png') });
      if (CHECKS[n]) await CHECKS[n](i);
      assert(!errors.length, '頁面有錯誤：\n' + errors.join('\n'));
      console.log(`ok   ${n}  ${i.tris} 個三角形、${i.calls} 次繪製、距離 ${i.d.toFixed(1)}`);
    } catch (e) { bad++; console.log(`FAIL ${n}  ${e.message.split('\n').slice(0, 6).join('\n     ')}${errors.length ? '\n     ' + errors.slice(0, 4).join('\n     ') : ''}`); }
    await page.close();
  }
  await browser.close(); srv.close(); if (bad) process.exit(1); console.log('shots ok');
})();
