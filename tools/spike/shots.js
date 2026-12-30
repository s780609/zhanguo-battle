const { chromium } = require('playwright'); const http = require('http'), fs = require('fs'), path = require('path');
const mime = { html: 'text/html', js: 'text/javascript', glb: 'model/gltf-binary', png: 'image/png' };
const srv = http.createServer((q, s) => { const f = path.join(__dirname, q.url.split('?')[0]); fs.readFile(f, (e, d) => { if (e) { s.writeHead(404); s.end(); } else { s.writeHead(200, { 'content-type': mime[f.split('.').pop()] || 'application/octet-stream' }); s.end(d); } }); }).listen(8124);
(async () => {
  const b = await chromium.launch({ args: ['--use-gl=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  for (const a of process.argv.slice(2)) { const [name, qs, scale] = a.split('|');
    const p = await b.newPage({ viewport: { width: 1280, height: 800 }, deviceScaleFactor: +(scale || 1) }); p.on('pageerror', e => console.log('ERR', e.message)); p.on('console', m => m.type() === 'error' && console.log('C', m.text()));
    await p.goto('http://localhost:8124/viewer.html?' + qs); await p.waitForFunction(() => document.title.startsWith('ready'), null, { timeout: 120000 }); console.log(name, await p.title()); await p.screenshot({ path: 'out/' + name + '.png' }); await p.close(); }
  await b.close(); srv.close();
})();
