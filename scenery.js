/* 戰場景物的幾何體：樹、石、草叢、野花、天空、遠山。只產生幾何體，不碰場景。
   用到 models.js 的 merge、cyl、ball、lit */
const sceneRand = seed => { let s = seed * 9301 + 49297; return () => (s = (s * 16807) % 2147483647) / 2147483647; };
function pineGeo(v = 0) {                       // 三種樹形：矮胖、中等、高瘦
  const r = sceneRand(v + 3), n = 3 + v, slim = v === 2 ? .8 : 1, L = [cyl(.14, .24, 2.2, 0, 1.1, 0, 0x4a3328, 0, 5)];
  for (let i = 0; i < n; i++) { const t = i / (n - 1); L.push(lit(cyl(.15, (1.9 - 1.15 * t) * slim, 1.5, (r() - .5) * .16, 2.3 + i * 1.05, (r() - .5) * .16, i % 2 ? 0x3a5c48 : 0x2e4c40, 0, 6), .9 + t * .25)); }
  L.push(cyl(0, .5 * slim, 1, 0, 2.5 + n * 1.05, 0, 0x4a6e54, 0, 6)); return merge(L);
}
function leafGeo(v = 0) {                       // 闊葉樹：圓冠、高冠
  const L = [cyl(.16, .28, v ? 3 : 2.4, 0, v ? 1.5 : 1.2, 0, 0x5a4030, 0, 5)], blobs = v ? [[0, 4.2, 0, 1.25], [.3, 5.5, .2, 1], [-.2, 6.5, -.1, .7]] : [[0, 3.6, 0, 1.6], [1, 3.1, .4, 1.1], [-.9, 3.3, -.5, 1.2], [.2, 4.5, -.3, 1.1]];
  for (const [x, y, z, r] of blobs) L.push(lit(ball(r, x, y, z, v ? 0x7a9440 : 0x6a8a3a, 0, v ? 1.15 : .8), .78 + y * .055)); return merge(L);
}
function rockGeo(v = 0) {                       // 三種形狀：扁、尖、圓
  const g = new THREE.IcosahedronGeometry(1, 0), p = g.attributes.position, sy = [.62, 1.05, .8][v % 3];
  for (let i = 0; i < p.count; i++) p.setXYZ(i, p.getX(i) * (1.15 + Math.sin(i * (v + 1.7)) * .22), Math.max(-.3, p.getY(i) * sy * (1 + Math.cos(i * 2.3 + v) * .15)), p.getZ(i) * (1 + Math.sin(i * 1.3 + v * 2) * .15));
  return merge([{ geo: g, color: v % 2 ? 0x968c82 : 0x8b8088 }]);
}
/* 草叢和野花直接組頂點：根部深、葉尖亮，法線一律朝上，受光才會和地面一致。顏色由每叢的 instanceColor 再染一次 */
function tuft(blades, flower) {
  const P = [], C = [], N = [];
  blades.forEach(([a, h, lean], i) => { const c = Math.cos(a), s = Math.sin(a), w = .045, ox = c * .05 * (i % 3 - 1), oz = s * .05 * (i % 2 ? 1 : -1);
    const A = [ox - s * w, 0, oz + c * w], B = [ox + s * w, 0, oz - c * w], T = [ox + c * lean, h, oz + s * lean];
    P.push(...A, ...B, ...T, ...B, ...A, ...T); for (let k = 0; k < 2; k++) C.push(.74, .74, .74, .74, .74, .74, 1.08, 1.08, 1.08); });      // 正反各一片：雙面材質會把背面的法線翻向下，草會發黑
  if (flower) { const [x, y, z, r] = flower, q = [[x, y + r, z], [x - r, y - r * .4, z - r], [x + r, y - r * .4, z - r], [x, y - r * .4, z + r]]; for (const [a, b, c] of [[0, 1, 2], [0, 2, 3], [0, 3, 1], [1, 3, 2]]) { P.push(...q[a], ...q[b], ...q[c]); for (let i = 0; i < 3; i++) C.push(2.4, 2.4, 2.4); } }
  for (let i = 0; i < P.length; i += 3) N.push(0, 1, 0);
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(N, 3)); return g;
}
function grassGeo() { return tuft([[0, .3, .08], [1.5, .24, .1], [3.1, .34, .06], [4.6, .22, .11]]); }
function flowerGeo() { return tuft([[.4, .22, .05], [2.6, .18, .07]], [.02, .3, 0, .05]); }
function skyGeo(top, horizon) {                 // 漸層天空球：地平線以下都是地平線色，和霧同色
  const g = new THREE.SphereGeometry(600, 20, 12), p = g.attributes.position, C = [], a = new THREE.Color(top), b = new THREE.Color(horizon), c = new THREE.Color();
  for (let i = 0; i < p.count; i++) { c.copy(b).lerp(a, Math.pow(Math.min(1, Math.max(0, p.getY(i) / 330)), .8)); C.push(c.r, c.g, c.b); }
  g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); return g;
}
function hillsGeo(color, seed = 1) {            // 地平線上一圈低多邊形遠山
  const r = sceneRand(seed), L = [];
  for (let i = 0; i < 44; i++) { const a = i / 44 * Math.PI * 2 + r() * .1, d = 330 + r() * 50, h = 24 + r() * 54; L.push(lit({ geo: new THREE.ConeGeometry(48 + r() * 50, h, 5).rotateY(r() * 3).translate(Math.cos(a) * d, h / 2 - 6, Math.sin(a) * d), color }, .9 + r() * .2)); }
  return merge(L);
}
