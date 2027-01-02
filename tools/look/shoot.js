// 用沒有視窗的 Chromium 把 Look.cs 倒出來的東西畫成圖，由 look.sh 呼叫
const http = require('http'), fs = require('fs'), path = require('path'), { chromium } = require('playwright'), hlsl = require('./hlsl.js');
const [repo, size, ...names] = process.argv.slice(2), [w, h] = size.split('x').map(Number), dir = __dirname;
(async () => {
  const srv = http.createServer((q, r) => { const u = q.url.split('?')[0], f = u.startsWith('/art/') ? repo + '/Assets/Resources/Art/' + u.slice(5) : u === '/' ? dir + '/page.html' : dir + u; fs.readFile(f, (e, b) => { if (e) { r.writeHead(404); r.end(); } else { r.writeHead(200, { 'content-type': f.endsWith('.html') ? 'text/html' : 'application/octet-stream' }); r.end(b); } }); }).listen(0);
  await new Promise(k => srv.on('listening', k));
  const sh = {}; for (const n of ['RealmLand', 'RealmTree', 'RealmWater', 'RealmThing', 'RealmTown', 'RealmFigure', 'RealmRoad', 'RealmTreeShade']) sh[n] = hlsl.load(`${repo}/Assets/Shaders/${n}.shader`);
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }), p = await b.newPage({ viewport: { width: w, height: h } });
  p.on('console', m => /GPU stall/.test(m.text()) || console.log('頁面：', m.text())); p.on('pageerror', e => console.log('錯誤：', String(e).slice(0, 1500)));
  await p.goto(`http://localhost:${srv.address().port}/`);
  const t0 = Date.now(); const bad = await p.evaluate(async ([w, h, sh]) => { try { await init(w, h, sh); } catch (e) { return String(e && e.stack || e); } }, [w, h, sh]);
  if (bad) { console.log(bad.slice(0, 3000)); process.exit(1); }
  console.log('準備', Date.now() - t0, 'ms');
  for (const n of names) {
    const e = await p.evaluate(async n => { try { return await draw(n); } catch (e) { return String(e && e.stack || e); } }, n);
    if (typeof e == 'string') { console.log(n, e.slice(0, 1500)); process.exitCode = 1; continue; }
    await p.screenshot({ path: `${dir}/png/${n}.png` }); console.log(`${n}.png`, e, 'ms');
  }
  await b.close(); srv.close();
})();
