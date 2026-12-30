{
const $ = i => document.getElementById(i), cv = $('cv');
const still = matchMedia('(prefers-reduced-motion:reduce)').matches;
const R = new THREE.WebGLRenderer({ canvas: cv, antialias: true, powerPreference: 'high-performance' });
R.setPixelRatio(Math.min(2, devicePixelRatio || 1));
const scene = new THREE.Scene(), cam = new THREE.PerspectiveCamera(45, 1, .3, 900);
scene.background = new THREE.Color(); scene.fog = new THREE.Fog(0, 130, 400);
const hemi = new THREE.HemisphereLight(), sun = new THREE.DirectionalLight(); scene.add(hemi, sun, sun.target);
R.shadowMap.type = THREE.PCFSoftShadowMap; sun.shadow.mapSize.set(2048, 2048); sun.shadow.bias = -.0006; sun.shadow.normalBias = .04;
const SUN = new THREE.Vector3(0, 1, 0), LR = new THREE.Vector3(), LU = new THREE.Vector3(), depthMat = soldierDepthMaterial(); let shHalf = 0;
const fire = new THREE.PointLight(0xff8a35, 0, 60, 1.6); scene.add(fire);

let w, all = [], meshes = [], hoverU = null, state = 'title', paused = false, rate = 1, lineMode = false, multi = false, sound = true, acc = 0, last = 0, uiT = 0, msg = null, msgT = 0, time = 0, attacked = false;
let seed = 11; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

const S = new Set(); let plan = null, pings = [];                    // S 是目前選取的部隊
/* ---- 地形與景物，每張地圖一套光線 ---- */
const LOOK = {
  maling: { top: 0x3d3558, grass: 0x6f7a42, sky: 0x6d4c63, hemi: [0x9d8fd0, 0x5c4038, .78], sun: [0xffbd84, .98, -80, 46, 24], floor: 0x9d8a52, high: 0x56683f, rock: 0x74645a, path: 0xc9ab7c, blob: .42 },
  plain: { top: 0x6f9fc4, grass: 0x8fa04a, sky: 0xb9cdd2, hemi: [0xe2eef4, 0x9a8350, .62], sun: [0xfff0cc, .62, -60, 80, 40], floor: 0xb5a655, high: 0x8c9a4a, rock: 0x94845f, path: 0xd0b67c, blob: .3 },
  pass: { top: 0x8fa9c2, grass: 0xa39a52, sky: 0xd3b68e, hemi: [0xf2e2c4, 0x8a6444, .62], sun: [0xffd9a0, .7, -90, 60, 20], floor: 0xc49c60, high: 0x9a8a4c, rock: 0xa8714a, path: 0xdcbb82, blob: .34 },
  river: { top: 0x76a0b6, grass: 0x7f9a48, sky: 0xb4c6c2, hemi: [0xdfeeea, 0x6f7450, .66], sun: [0xfff2d6, .52, -70, 70, -30], floor: 0x8f9c52, high: 0x6e8a48, rock: 0x8a8468, path: 0xb9a878, blob: .28 },
};
const M = new THREE.Matrix4(), Q = new THREE.Quaternion(), V = new THREE.Vector3(), Sc = new THREE.Vector3(), UP = new THREE.Vector3(0, 1, 0);
const TZ = MALING.tree.z; setMap('maling'); const TX = road(TZ) + 5.5, TH = height(TX, TZ), lam = new THREE.MeshLambertMaterial({ vertexColors: true });
let env = null, envId = null, sky = null;
/* 畫質兩檔。高：陰影貼圖；低：腳下圓斑、草叢四分之一。觸控裝置預設低。切換只改繪製設定，不動戰況 */
let quality = matchMedia('(pointer:coarse)').matches ? 'low' : 'high';
const REACH = { x: 80, z0: -125, z1: 105, d: 190 };      // 鏡頭能走多遠、拉多高，buildEnv 依地圖設定
function applyQuality() {
  const hi = quality === 'high'; R.shadowMap.enabled = sun.castShadow = hi; blob.visible = !hi;
  const gm = env && env.userData.grassMesh; if (gm) gm.count = hi ? gm.userData.full : Math.ceil(gm.userData.full / 4); if (env) env.userData.shadows = hi;
  scene.traverse(o => { if (o.material) o.material.needsUpdate = true; }); document.getElementById('qual').textContent = '畫質：' + (hi ? '高' : '低');
}
const GRASS = 20000, hash = (x, z) => { const s = Math.sin(x * 127.1 + z * 311.7) * 43758.5453; return s - Math.floor(s); };
const grassMat = new THREE.MeshLambertMaterial({ vertexColors: true }), skyMat = new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.BackSide, fog: false, depthWrite: false }), farMat = new THREE.MeshBasicMaterial({ vertexColors: true, fog: false });
const rutMat = new THREE.MeshBasicMaterial({ color: 0x1c120c, transparent: true, opacity: .17, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 });
const borderMat = new THREE.MeshBasicMaterial({ color: 0xb23423, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 });
const waterMat = new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity: .78, depthWrite: false });
waterMat.onBeforeCompile = s => { s.uniforms.uTime = ANIM_TIME; s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nuniform float uTime;').replace('#include <begin_vertex>', 'vec3 transformed = position; transformed.y += sin(position.x*.3+uTime*1.2)*.05 + sin(position.z*.7+position.x*.11+uTime*.8)*.04;'); };
function buildEnv(id) {
  if (envId === id) return; envId = id; seed = 11; setMap(id); if (env) { scene.remove(env); env.traverse(o => { if (o.geometry) o.geometry.dispose(); if (o.isInstancedMesh) o.dispose(); if (o.material && o.material.userData.own) { if (o.material.map) o.material.map.dispose(); o.material.dispose(); } }); }
  env = new THREE.Group(); scene.add(env); const K = LOOK[id], mal = id === 'maling';
  scene.background.set(K.sky); scene.fog.color.set(K.sky); scene.fog.near = mal ? 130 : 180; scene.fog.far = mal ? 400 : 500; Object.assign(REACH, mal ? { x: 80, z0: -125, z1: 105, d: 190 } : { x: 128, z0: -148, z1: 178, d: 230 }); hemi.color.set(K.hemi[0]); hemi.groundColor.set(K.hemi[1]); hemi.intensity = K.hemi[2]; sun.color.set(K.sun[0]); sun.intensity = K.sun[1]; SUN.set(K.sun[2], K.sun[3], K.sun[4]).normalize(); LR.crossVectors(UP, SUN).normalize(); LU.crossVectors(SUN, LR); blob.material.opacity = K.blob;
  const X1 = mal ? 141 : 200, X0 = -X1, Z0 = mal ? -240 : -220, Z1 = mal ? 210 : 220, c = new THREE.Color(), t = new THREE.Color();
  const BD = (mal ? MALING : fieldScenario('qin', 'wei', id)).bounds, outside = (x, z) => Math.max(BD.x0 - x, x - BD.x1, BD.z0 - z, z - BD.z1);      // 部隊走不出去的範圍
  const pathX = z => mal ? road(z) : id === 'pass' ? 5 * Math.sin(z / 20) : id === 'river' ? (z > 0 ? FORDS[1] : FORDS[0]) + Math.sin(z / 22) * 4 : 9 * Math.sin(z / 40);
  const steepAt = (x, z) => Math.hypot(height(x + 1, z) - height(x - 1, z), height(x, z + 1) - height(x, z - 1)) / 2;
  const col = (x, z) => {                     // 地面顏色，逐頂點算；同一點永遠同色，相鄰三角形才接得起來
    const h = height(x, z), steep = steepAt(x, z), d = Math.abs(x - pathX(z));
    if (mal) { const hw = halfWidth(z); c.set(K.floor).lerp(t.set(K.high), smooth(hw + 9, hw + 22, d)); c.lerp(t.set(K.rock), smooth(.35, .8, steep)); c.lerp(t.set(K.path), 1 - smooth(3.2, 6, d + Math.sin(z * .3) * .7)); }
    else { c.set(K.floor).lerp(t.set(K.high), clamp(smooth(1.5, 7, h) + Math.sin(x * .09 + 1) * Math.sin(z * .07) * .4, 0, 1)); c.lerp(t.set(K.rock), smooth(.3, .75, steep));
      c.lerp(t.set(K.path), (1 - smooth(2.5, 5, d + Math.sin(z * .3) * .7)) * .8);
      if (id === 'river') c.lerp(t.set(0xc2b282), 1 - smooth(8, 14, Math.abs(z - river(x)) + Math.sin(x * .4) * .8)); }
    const wd = wood(x, z); if (wd) c.lerp(t.set(K.high).multiplyScalar(.62), wd * .6);      // 林地顏色深一階，遠看也分得出範圍
    const o = smooth(0, 2.5, outside(x, z)); if (o) c.lerp(t.set(K.sky), o * .16).multiplyScalar(1 - o * .24);      // 界外壓暗、偏霧色
    c.offsetHSL(0, 0, (Math.sin(x * .07 + 1) * Math.sin(z * .06) * .6 + Math.sin(x * .23 + z * .31) * .25 + (hash(x, z) - .5) * .6) * .026); return c;
  };
  /* 地面：戰場範圍內細格（馬陵 1.5 公尺、自由會戰 2 公尺），外圍粗一倍。細格邊界上的奇數點取兩側平均，和粗格才接得上、不會裂縫 */
  const FINE = mal ? 1.5 : 2, FX = mal ? 90 : 136, FZ1 = mal ? 114 : 156, FZ0 = mal ? -168 : -156, P = [], C = [];
  const grid = (x0, x1, z0, z1, S, fine) => {
    const nx = Math.round((x1 - x0) / S), nz = Math.round((z1 - z0) / S), W = nx + 1, H = new Float32Array(W * (nz + 1)), K3 = new Float32Array(W * (nz + 1) * 3);
    for (let i = 0; i <= nx; i++) for (let j = 0; j <= nz; j++) { const x = x0 + i * S, z = z0 + j * S, k = i + j * W, m = col(x, z); K3[k * 3] = m.r; K3[k * 3 + 1] = m.g; K3[k * 3 + 2] = m.b;
      H[k] = fine && (i === 0 || i === nx) && j % 2 ? (height(x, z - S) + height(x, z + S)) / 2 : fine && (j === 0 || j === nz) && i % 2 ? (height(x - S, z) + height(x + S, z)) / 2 : height(x, z); }
    for (let i = 0; i < nx; i++) for (let j = 0; j < nz; j++) { const x = x0 + i * S, z = z0 + j * S; if (!fine && x >= -FX && x + S <= FX && z >= FZ0 && z + S <= FZ1) continue;
      for (const [a, b] of [[0, 0], [0, 1], [1, 0], [1, 0], [0, 1], [1, 1]]) { const k = i + a + (j + b) * W; P.push(x + a * S, H[k], z + b * S); C.push(K3[k * 3], K3[k * 3 + 1], K3[k * 3 + 2]); } }
  };
  grid(-FX, FX, FZ0, FZ1, FINE, true); grid(X0, X1, Z0, Z1, FINE * 2, false);
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.computeVertexNormals(); const land = new THREE.Mesh(g, lam); land.receiveShadow = true; env.add(land);
  const far = new THREE.Mesh(new THREE.PlaneGeometry(1400, 1400).rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color: K.floor })); far.material.userData.own = true; far.position.y = -4; env.add(far);       // 地圖外一路鋪到霧裡，遠山才不會懸空
  sky = new THREE.Mesh(skyGeo(K.top, K.sky), skyMat); sky.renderOrder = -10; sky.frustumCulled = false; env.add(sky);
  env.add(new THREE.Mesh(hillsGeo(c.set(K.sky).lerp(t.set(K.rock), .38).multiplyScalar(.92).getHex(), id.length), farMat));
  { const P = []; for (const s of [-1, 1]) for (let z = Z0 + 20; z < Z1 - 20; z += 2) { if (id === 'river' && Math.abs(z) < 14) continue; const q = [[z, -.17], [z + 2, -.17], [z, .17], [z, .17], [z + 2, -.17], [z + 2, .17]]; for (const [zz, o] of q) { const x = pathX(zz) + s * .9 + o + Math.sin(zz * .21) * .12; P.push(x, height(x, zz) + .05, zz); } }
    const rg = new THREE.BufferGeometry(); rg.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); const ruts = new THREE.Mesh(rg, rutMat); ruts.renderOrder = 1; env.add(ruts); }      // 路上的兩道車轍
  const men = mal ? createBattle(MALING).men.filter(m => m.u.side === 0) : [], W1 = new THREE.Color(1, 1, 1), info = env.userData = { grass: 0, trees: 0, sky: true, hills: true, border: 0, wooded: 0, stray: 0 };
  { /* 戰場邊界：貼地一圈紅漆界線，每十二公尺一根掛紅布的界樁 */
    const P = [], posts = [], edges = [[BD.x0, BD.z0, 1, 0, BD.x1 - BD.x0], [BD.x1, BD.z0, 0, 1, BD.z1 - BD.z0], [BD.x1, BD.z1, -1, 0, BD.x1 - BD.x0], [BD.x0, BD.z1, 0, -1, BD.z1 - BD.z0]];
    for (const [x0, z0, dx, dz, len] of edges) { const n = Math.round(len / 1.5), s = len / n, at = (i, o) => { const x = x0 + dx * s * i + dz * o, z = z0 + dz * s * i - dx * o; return [x, height(x, z) + .07, z]; };
      for (let i = 0; i < n; i++) P.push(...at(i, -.22), ...at(i + 1, -.22), ...at(i, .22), ...at(i, .22), ...at(i + 1, -.22), ...at(i + 1, .22));
      for (let i = 0, m = Math.round(len / 12); i < m; i++) { const x = x0 + dx * len / m * i, z = z0 + dz * len / m * i, h = height(x, z); posts.push(cyl(.09, .13, 1.9, x, h + .85, z, 0x4a3324, 0, 5), box(.2, .12, .2, x, h + 1.84, z, 0xb23423), box(dx ? .5 : .04, .32, dx ? .04 : .5, x + dx * .3, h + 1.5, z + dz * .3, 0xb23423)); info.border++; } }
    const bg = new THREE.BufferGeometry(); bg.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); const line = new THREE.Mesh(bg, borderMat); line.renderOrder = 1; env.add(line);
    const pm = new THREE.Mesh(merge(posts), lam); pm.castShadow = pm.receiveShadow = true; env.add(pm); }
  /* 批次擺放：pick() 回傳 [x, z, 大小, 顏色]，回傳空值就重抽 */
  const put = (geo, n, pick, mat = lam, sink = .15, shadow = true) => { const I = new THREE.InstancedMesh(geo, mat, n); let k = 0; for (let i = 0; i < n * 12 && k < n; i++) { const p = pick(); if (!p) continue; Q.setFromAxisAngle(UP, rnd() * 7); I.setColorAt(k, p[3] || c.copy(W1).multiplyScalar(.86 + rnd() * .24)); I.setMatrixAt(k++, M.compose(V.set(p[0], height(p[0], p[1]) - sink, p[1]), Q, Sc.set(p[2], p[2] * (.85 + rnd() * .4), p[2]))); } I.count = k; I.frustumCulled = false; I.castShadow = shadow; I.receiveShadow = true; env.add(I); return I; };
  const trees = (n, pick, leafy) => { for (let v = 0; v < 3; v++) { put(pineGeo(v), Math.round(n * (1 - leafy) / 3), pick); info.trees++; } if (leafy) for (let v = 0; v < 2; v++) { put(leafGeo(v), Math.round(n * leafy / 2), pick); info.trees++; } };
  const rocks = (n, pick) => { for (let v = 0; v < 3; v++) put(rockGeo(v), Math.round(n / 3), pick); };
  if (mal) {
    trees(640, () => { const x = -135 + rnd() * 270, z = -225 + rnd() * 400, d = Math.abs(x - road(z)); if (d < halfWidth(z) + 20 || men.some(m => Math.hypot(m.x - x, m.z - z) < 3.4)) return; if (d < 48 && Math.abs(z) < 60 && rnd() < .4) return; return [x, z, .8 + rnd() * .75]; }, .08);
    rocks(150, () => { const x = -70 + rnd() * 140, z = -200 + rnd() * 340, d = Math.abs(x - road(z)), hw = halfWidth(z); if (d < hw - 2 || d > hw + 14 || men.some(m => Math.hypot(m.x - x, m.z - z) < 3)) return; return [x, z, .5 + rnd() * rnd() * 2.6]; });
    const logs = []; for (let i = 0; i < 9; i++) { const z = 61 + rnd() * 3.5, x = road(z) - 11 + i * 2.7; logs.push({ geo: new THREE.CylinderGeometry(.3, .38, 5.5, 6).rotateZ(1.35 + rnd() * .3).rotateY((rnd() - .5) * 1.1).translate(x, height(x, z) + .4 + (i % 3) * .3, z), color: 0x6b4a34 }); }
    const lg = new THREE.Mesh(merge(logs), lam); lg.castShadow = lg.receiveShadow = true; env.add(lg);
    const tr = new THREE.Mesh(merge([cyl(.45, .85, 7, 0, 3.5, 0, 0xe9dcc0, 0, 8), cyl(.12, .3, 4, 1.1, 7.6, 0, 0x6b5140, 0, 5, -.7), cyl(.1, .28, 4.2, -1, 7.8, .3, 0x6b5140, 0, 5, .6), cyl(.08, .2, 3, .1, 8.6, -.8, 0x6b5140, 0, 5, 0, -.5)]), lam); tr.position.set(TX, TH, TZ); tr.castShadow = true; env.add(tr);
    const cc = document.createElement('canvas'); cc.width = 64; cc.height = 512; const k = cc.getContext('2d'); k.fillStyle = '#efe3c8'; k.fillRect(0, 0, 64, 512); k.fillStyle = '#2a1512'; k.font = '900 50px "Noto Serif TC","Songti TC",serif'; k.textAlign = 'center'; k.textBaseline = 'middle';
    [...'龐涓死于此樹之下'].forEach((ch, i) => k.fillText(ch, 32, 34 + i * 63));
    const s1 = new THREE.Mesh(new THREE.PlaneGeometry(.8, 5.4), new THREE.MeshLambertMaterial({ map: new THREE.CanvasTexture(cc) })); s1.material.userData.own = true; s1.position.set(TX, TH + 3.6, TZ + .9); s1.rotation.x = -.05; const s2 = s1.clone(); s2.position.z = TZ - .9; s2.rotation.set(.05, Math.PI, 0); env.add(s1, s2);
  } else {
    /* 界內的樹只長在 WOODS 裡，看到樹就知道有林中效果；界外的山坡只零星種一些 */
    const area = WOODS[id].map(([, , rx, rz]) => Math.PI * rx * rz), total = area.reduce((s, a) => s + a, 0), set = [], inWood = Math.min(420, Math.round(total / 30));
    trees(inWood, () => { let k = rnd() * total, i = 0; while (k > area[i] && i < area.length - 1) k -= area[i++]; const [a, b, rx, rz] = WOODS[id][i], q = Math.sqrt(rnd()) * .97, th = rnd() * Math.PI * 2, x = a + Math.cos(th) * rx * q, z = b + Math.sin(th) * rz * q;
      if (set.some(p => Math.hypot(p[0] - x, p[1] - z) < 3.6) || (id === 'river' && Math.abs(z - river(x)) < 11)) return; set.push([x, z]); wood(x, z) > .3 ? info.wooded++ : info.stray++; return [x, z, .75 + rnd() * .6]; }, id === 'pass' ? .15 : .45);
    trees(90, () => { const x = X0 + 8 + rnd() * (X1 - X0 - 16), z = Z0 + 8 + rnd() * (Z1 - Z0 - 16); return outside(x, z) < 9 ? null : [x, z, .8 + rnd() * .8]; }, .2);
    rocks(id === 'plain' ? 60 : 170, () => { const x = (rnd() - .5) * 2 * (BD.x1 + 35), z = (rnd() - .5) * 2 * (BD.z1 + 40); if (id === 'river') { const d = Math.abs(z - river(x)); if (d < 7.5 || d > 13 || fordAt(x) > .1) return; return [x, z, .4 + rnd() * rnd() * 1.6]; } if (id === 'pass') { const d = Math.abs(x - 5 * Math.sin(z / 20)); if (Math.abs(z) > 44 || d < 17 || d > 40) return; return [x, z, .5 + rnd() * rnd() * 3]; } if (outside(x, z) < 0 && rnd() < .8) return; return [x, z, .4 + rnd() * 1.3]; });
    if (id === 'river') {                    // 河面跟著河道彎，淺灘顏色淺，岸邊一圈白沫；起伏在頂點著色器裡
      const wg = new THREE.PlaneGeometry(400, 44, 160, 12).rotateX(-Math.PI / 2), p = wg.attributes.position, WC = [];
      for (let i = 0; i < p.count; i++) { const x = p.getX(i), dz = p.getZ(i); p.setZ(i, dz + river(x)); c.set(0x4f8e9c).lerp(t.set(0x9fcac2), fordAt(x) * .8).lerp(t.set(0xe6f2ea), smooth(6.8, 8.6, Math.abs(dz) + Math.sin(x * .9) * .5) * .75); WC.push(c.r, c.g, c.b); }
      wg.setAttribute('color', new THREE.Float32BufferAttribute(WC, 3)); const wa = new THREE.Mesh(wg, waterMat); wa.position.y = -.5; wa.renderOrder = 1; env.add(wa);
    }
  }
  /* 地面細節：草叢、碎石、野花。路上、水裡、陡坡不長 */
  const wild = () => { const x = (rnd() - .5) * 2 * (FX + 10), z = FZ0 - 8 + rnd() * (FZ1 - FZ0 + 16); if (Math.abs(x - pathX(z)) < 3.4 || (id === 'river' && Math.abs(z - river(x)) < 9.5) || steepAt(x, z) > .55) return; return [x, z]; };
  const tint = new THREE.Color(K.grass), gr = put(grassGeo(), GRASS, () => { const p = wild(); if (!p || (id === 'pass' && rnd() < .45)) return; return [p[0], p[1], .8 + rnd() * 1.1, col(p[0], p[1]).clone().lerp(tint, id === 'pass' ? .3 : .5).multiplyScalar(.96 + rnd() * .3)]; }, grassMat, 0, false);
  gr.userData.full = info.grass = gr.count; env.userData.grassMesh = gr; applyQuality();
  put(rockGeo(1), 520, () => { const x = (rnd() - .5) * 2 * (FX + 10), z = FZ0 + rnd() * (FZ1 - FZ0); return [x, z, .07 + rnd() * .14, col(x, z).clone().multiplyScalar(.8 + rnd() * .5)]; }, lam, .03, false);
  if (!mal && id !== 'pass') { const F = [0xf4efe0, 0xf0d36a, 0xd9b8e0]; put(flowerGeo(), 700, () => { const p = wild(); if (!p || Math.sin(p[0] * .11) + Math.sin(p[1] * .09 + 2) < .3) return; return [p[0], p[1], .9 + rnd() * .6, new THREE.Color(F[Math.floor(rnd() * 3)]).multiplyScalar(.42)]; }, grassMat, 0, false); }
}
const glow = glowTexture(), pts = (n, size, op) => { const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(n * 3), 3)); const p = new THREE.Points(g, new THREE.PointsMaterial({ map: glow, size, transparent: true, opacity: op, blending: THREE.AdditiveBlending, depthWrite: false, fog: false })); p.frustumCulled = false; scene.add(p); return p; };
const torch = pts(90, 3.6, 1), halo = pts(90, 13, .3), sparkP = pts(80, 1.5, 1); let sparks = [];
const flame = new THREE.Sprite(new THREE.SpriteMaterial({ map: glow, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, fog: false })); flame.visible = false; flame.position.set(TX - 1.4, TH + 1.6, TZ - 1); scene.add(flame);

/* ---- 貼地圖形、箭 ---- */
const flat = (geo, color, op, n) => { const m = new THREE.InstancedMesh(geo.rotateX(-Math.PI / 2), new THREE.MeshBasicMaterial({ color, transparent: true, opacity: op, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 }), n); m.frustumCulled = false; m.count = 0; scene.add(m); return m; };
const CROWD = 2400;                      // 兩軍全部的人都要有影子和圈
const blob = flat(new THREE.CircleGeometry(1, 8), 0x1c0f22, .42, CROWD), rings = flat(new THREE.RingGeometry(.72, .98, 12), 0xffffff, .95, CROWD), goals = flat(new THREE.RingGeometry(.5, .72, 8), 0xffe2a0, .9, CROWD), dots = flat(new THREE.CircleGeometry(1, 7), 0xffe2a0, .9, 400), hotDots = flat(new THREE.CircleGeometry(1, 7), 0xff3a22, .95, 400);
const lay = (I, k, x, z, h, sx, sz, lift = .09) => { const e = I.instanceMatrix.array, o = k * 16, gx = (height(x + .6, z) - h) / .6, gz = (height(x, z + .6) - h) / .6; e[o] = sx; e[o + 1] = gx * sx; e[o + 2] = 0; e[o + 3] = 0; e[o + 4] = 0; e[o + 5] = 1; e[o + 6] = 0; e[o + 7] = 0; e[o + 8] = 0; e[o + 9] = gz * sz; e[o + 10] = sz; e[o + 11] = 0; e[o + 12] = x; e[o + 13] = h + lift; e[o + 14] = z; e[o + 15] = 1; };
const boltG = new THREE.BoxGeometry(1.25, .07, .07), bolts = new THREE.InstancedMesh(boltG, new THREE.MeshBasicMaterial({ color: 0xfff0c8 }), 340), stuck = new THREE.InstancedMesh(boltG, new THREE.MeshLambertMaterial({ color: 0xb89b6c }), 320); let stuckN = 0;
[bolts, stuck].forEach(m => { m.frustumCulled = false; m.count = 0; scene.add(m); });
const AX = new THREE.Vector3(1, 0, 0), D3 = new THREE.Vector3(), ONE = new THREE.Vector3(1, 1, 1);
const aim = (I, k, x, y, z, dx, dy, dz) => { Q.setFromUnitVectors(AX, D3.set(dx, dy, dz).normalize()); I.setMatrixAt(k, M.compose(V.set(x, y, z), Q, ONE)); };

/* ---- 部隊 ---- */
const geoCache = {}, soldierMat = soldierMaterial(), poleGeo = new THREE.CylinderGeometry(.06, .06, 6.4, 5), poleMat = new THREE.MeshLambertMaterial({ color: 0x3a241c }); let flags = [], tags = [], cards = [];
let scen = MALING; const pick3 = { a: 'qi', b: 'qin', map: 'plain', budget: BUDGETS[1], army: null };      // army 是我方編制（兵種 → 隊數），null 表示用預設編制
function build() {
  buildEnv(scen.map);
  meshes.forEach(m => { scene.remove(m); m.geometry.dispose(); m.dispose(); }); flags.forEach(f => { scene.remove(f); f.cloth.geometry.dispose(); f.cloth.material.map.dispose(); f.cloth.material.dispose(); }); meshes = []; flags = [];      // 每次重建都要把上一批還給顯示卡 stuckN = 0; stuck.count = 0; sparks = [];
  w = createBattle(scen); all = w.men.slice(); const by = {};
  for (const m of all) { const k = m.u.type + m.u.state + (m.lead ? 'L' : ''); (by[k] ||= []).push(m); }
  for (const k in by) {
    const a = by[k], g = (geoCache[k] ||= soldierGeo(a[0].u.type, a[0].u.state, a[0].lead)).clone(); g.setAttribute('aAnim', new THREE.InstancedBufferAttribute(new Float32Array(a.length * 4), 4));
    const I = new THREE.InstancedMesh(g, soldierMat, a.length); I.frustumCulled = false; I.castShadow = I.receiveShadow = true; I.customDepthMaterial = depthMat; I.instanceMatrix.setUsage(THREE.DynamicDrawUsage); scene.add(I); meshes.push(I);
    a.forEach((m, i) => { m.I = I; m.i = i; m.done = false; m.off = (m.id * 7919 % 100) / 100; });
  }
  for (const u of w.units) {
    const f = new THREE.Group(), tex = flagTexture(u.general ? u.general[0] : w.sc.names[u.side], u.state), s = u.general ? 1.35 : 1;
    const pole = new THREE.Mesh(poleGeo, poleMat); pole.position.y = 3.2; pole.castShadow = true;
    const cloth = new THREE.Mesh(new THREE.PlaneGeometry(1.7 * s, 2.5 * s), new THREE.MeshLambertMaterial({ map: tex, side: THREE.DoubleSide, emissive: 0x3a2a24 })); cloth.position.set(.9 * s, 5.3, 0); cloth.castShadow = true; f.add(pole, cloth); f.u = u; f.cloth = cloth; scene.add(f); flags.push(f);
  }
  $('tags').innerHTML = w.units.map(u => `<div class="tag" style="--c:${PAL[u.state].ui}"><span></span><i></i></div>`).join(''); tags = [...$('tags').children];
  const mine = w.units.filter(u => u.side === 0); $('cards').innerHTML = '<button id="all" aria-label="全選">全</button>' + mine.map((u, i) => `<button class="card" style="--c:${PAL[u.state].ui}" data-i="${i}"><em>${i + 1}</em><b>${u.name}</b><small></small><i></i></button>`).join(''); cards = [...$('cards').querySelectorAll('.card')]; cards.forEach((c, i) => c.u = mine[i]); $('cards').style.setProperty('--n', mine.length); $('cards').style.setProperty('--h', Math.ceil(mine.length / 2)); $('cards').classList.toggle('two', mine.length > 6);      // 窄螢幕上超過六隊就排兩列
  S.clear(); hoverU = null; plan = null; pings = []; acc = 0; attacked = false; msg = null; fire.intensity = 0; flame.visible = false;
}

/* ---- 鏡頭 ---- */
const C = { x: 0, z: 0, d: 100, yaw: 0, tilt: 0 }; let tween = null;
const NEAR = 6, near = () => smooth(NEAR, 30, C.d), mix = (a, b, k) => a + (b - a) * k;      // near()：0 是拉到最近，1 是距離 30 以上
const pitch = () => clamp(mix(.21, .68 + smooth(30, 170, C.d) * .34, near()) + C.tilt, mix(.12, .28, near()), 1.45);   // 30 以內俯角放平，最近約 12 度
function setCam() {
  C.x = clamp(C.x, -REACH.x, REACH.x); C.z = clamp(C.z, REACH.z0, REACH.z1); C.d = clamp(C.d, NEAR, REACH.d);
  const p = pitch(), n = near(), gh = height(C.x, C.z), y = mix(gh + 1.3, gh * .6 + 1, n), k = Math.cos(p) * C.d; cam.position.set(C.x + Math.sin(C.yaw) * k, y + Math.sin(p) * C.d, C.z + Math.cos(C.yaw) * k);
  const g = height(cam.position.x, cam.position.z) + mix(1.1, 4, n); if (cam.position.y < g) cam.position.y = g; cam.lookAt(C.x, y, C.z); cam.updateMatrixWorld(); if (sky) sky.position.copy(cam.position);
  /* 陰影貼圖只罩住鏡頭附近：範圍隨距離分幾級，中心往鏡頭前方推一些。
     中心要在光源自己的左右、上下軸（LR、LU）上對齊貼圖格，移動時影子邊緣才不會爬動 */
  const half = [45, 70, 120].find(h => h >= C.d * 1.15) || 120, tex = half * 2 / 2048, sc = sun.shadow.camera;
  if (half !== shHalf) { shHalf = half; sc.left = sc.bottom = -half; sc.right = sc.top = half; sc.near = 1; sc.far = 560; sc.updateProjectionMatrix(); }
  V.set(C.x - Math.sin(C.yaw) * half * .3, gh, C.z - Math.cos(C.yaw) * half * .3); const a = Math.round(V.dot(LR) / tex) * tex, b = Math.round(V.dot(LU) / tex) * tex, d = V.dot(SUN);
  sun.target.position.set(LR.x * a + LU.x * b + SUN.x * d, LR.y * a + LU.y * b + SUN.y * d, LR.z * a + LU.z * b + SUN.z * d); sun.position.copy(sun.target.position).addScaledVector(SUN, 280); sun.target.updateMatrixWorld();
}
const view = () => w.sc.field ? { x: 0, z: 56, d: cam.aspect < .8 ? 165 : 130, yaw: 0 } : cam.aspect < .8 ? { x: 0, z: 14, d: 152, yaw: 0 } : { x: 0, z: 14, d: 108, yaw: 0 };
const fly = (to, s) => { tween = { from: { ...C }, to: { tilt: 0, ...to }, t: 0, s: still ? .01 : s }; };
function size() { const W = innerWidth, H = innerHeight; R.setSize(W, H, false); cam.aspect = W / H; cam.fov = W < H ? 54 : 42; cam.updateProjectionMatrix(); }
const ray = new THREE.Raycaster(), ndc = new THREE.Vector2();
function ground(px, py) {                 // 螢幕座標 → 地面
  ndc.set(px / innerWidth * 2 - 1, 1 - py / innerHeight * 2); ray.setFromCamera(ndc, cam); const o = ray.ray.origin, d = ray.ray.direction; let a = 0;
  for (let t = 5; t < 520; t += 2) { if (o.y + d.y * t < height(o.x + d.x * t, o.z + d.z * t)) { let lo = a, hi = t; for (let i = 0; i < 8; i++) { const m = (lo + hi) / 2; o.y + d.y * m < height(o.x + d.x * m, o.z + d.z * m) ? hi = m : lo = m; } return { x: o.x + d.x * hi, z: o.z + d.z * hi }; } a = t; } return null;
}
const proj = new THREE.Vector3(), toScreen = (x, y, z) => { proj.set(x, y, z).project(cam); return proj.z > 1 ? null : [(proj.x + 1) / 2 * innerWidth, (1 - proj.y) / 2 * innerHeight]; };
function pick(px, py) {                  // 點到人：量游標到「腳—頭」這條螢幕線段的距離。拉近後人很大，可點範圍跟著放寬
  let best = null, bk = 1;
  for (const m of w.men) {
    if (m.u.rout) continue; const a = toScreen(m.x, m.h + .1, m.z); if (!a) continue; const ax = a[0], ay = a[1], b = toScreen(m.x, m.h + (m.u.T.big ? 3 : m.u.T.cav ? 2.8 : 2), m.z); if (!b) continue;
    const vx = b[0] - ax, vy = b[1] - ay, L2 = vx * vx + vy * vy, t = L2 ? clamp(((px - ax) * vx + (py - ay) * vy) / L2, 0, 1) : 0, d = Math.hypot(ax + vx * t - px, ay + vy * t - py), k = d / Math.max(26, Math.sqrt(L2) * .3);
    if (k < bk) { bk = k; best = m.u; }
  }
  return best;
}

/* ---- 命令：可以同時指揮多支部隊 ---- */
const live = u => !u.rout && u.men.length > 0, picked = () => [...S].filter(live), mine = () => w.units.filter(u => u.side === 0);
const only = (...u) => { S.clear(); u.forEach(x => S.add(x)); };
const shooter = u => u.T.range && !u.T.mixed && !u.T.cav;
const meanAngle = us => Math.atan2(us.reduce((t, u) => t + Math.sin(u.a), 0), us.reduce((t, u) => t + Math.cos(u.a), 0));
const free = u => { u.auto = u.stand = false; };
const ping = (x, z, hot) => pings.push({ x, z, hot, t: 0 });
function goMove(us, x, z, queue) {         // 整群移動，保持彼此的相對位置
  const at = u => { const q = queue && (u.queue?.length ? u.queue[u.queue.length - 1] : u.goal); return q ? [q.x, q.z] : [u.cx, u.cz]; };
  const ps = us.map(at), cx = ps.reduce((t, p) => t + p[0], 0) / us.length, cz = ps.reduce((t, p) => t + p[1], 0) / us.length;
  const av = meanAngle(us), want = Math.atan2(z - cz, x - cx), turn = Math.hypot(x - cx, z - cz) > 5 ? angDiff(want - av) : 0, rot = Math.abs(turn) < 2.1 ? turn : 0, c = Math.cos(rot), s = Math.sin(rot);
  us.forEach((u, i) => { const ox = ps[i][0] - cx, oz = ps[i][1] - cz, tx = x + ox * c - oz * s, tz = z + ox * s + oz * c, a = u.a + rot; free(u); if (queue && u.goal) (u.queue ||= []).push({ x: tx, z: tz, a }); else orderMove(w, u, tx, tz, a); });
  ping(x, z); if (!w.sprung) tell('下令移動會暴露位置，離魏軍太近就會被發現。', 4);
}
function goAttack(us, foe) {
  if (!w.sprung) { tell('還沒放箭。先按「放箭」發動伏擊。', 4); return; }
  for (const u of us) { free(u); orderAttack(w, u, foe); } ping(foe.cx, foe.cz, true);
}
function layLine(us, A, B) {               // 沿 A→B 排開：近戰在前，弩兵在後，主將殿後
  const vx = B.x - A.x, vz = B.z - A.z, L = Math.hypot(vx, vz); if (L < 3) return null;
  const a = Math.atan2(-vx, vz), ex = vx / L, ez = vz / L, fx = Math.cos(a), fz = Math.sin(a), av = meanAngle(us), sx = -Math.sin(av), sz = Math.cos(av), mx = (A.x + B.x) / 2, mz = (A.z + B.z) / 2;
  const rest = us.filter(u => !u.general || us.length === 1), rows = [rest.filter(u => !shooter(u)), rest.filter(shooter), us.filter(u => !rest.includes(u))].filter(q => q.length), out = []; let back = 0, prev = 0;
  for (const row of rows) {
    row.sort((p, q) => (p.cx * sx + p.cz * sz) - (q.cx * sx + q.cz * sz)); const GAP = 3, sum = row.reduce((t, u) => t + u.men.length * u.T.gap, 0), room = L - GAP * (row.length - 1);
    const it = row.map(u => { const n = u.men.length, f = clamp(Math.round(room * n * u.T.gap / sum / u.T.gap) + 1, Math.min(3, n), Math.max(3, Math.ceil(n / 2))); return { u, f, W: (f - 1) * u.T.gap, D: Math.ceil(n / f) * u.T.gap }; });
    const depth = Math.max(...it.map(o => o.D)), total = it.reduce((t, o) => t + o.W, 0) + GAP * (it.length - 1); if (prev) back += prev / 2 + depth / 2 + 3; prev = depth; let p = -total / 2;
    for (const o of it) { const k = p + o.W / 2; p += o.W + GAP; out.push({ u: o.u, a, f: o.f, x: mx + ex * k - fx * back, z: mz + ez * k - fz * back }); }
  }
  return out;
}
function applyLine() { for (const o of plan) { free(o.u); orderMove(w, o.u, o.x, o.z, o.a, o.f); } if (!w.sprung) tell('下令移動會暴露位置，離魏軍太近就會被發現。', 4); plan = null; lineMode = false; }

/* ---- 滑鼠與觸控 ---- */
const P = new Map(); let g0 = null, mouse = null, lastTap = { t: 0 }, touch = matchMedia('(pointer:coarse)').matches;
const mode = t => { touch = t; document.body.classList.toggle('touch', t); }; mode(touch);
const turnBy = (dx, dy) => { C.yaw -= dx * .006; C.tilt = clamp(C.tilt + dy * .004, -.55, .6); };
const boxed = (a, b) => { const x0 = Math.min(a.x, b.x), x1 = Math.max(a.x, b.x), y0 = Math.min(a.y, b.y), y1 = Math.max(a.y, b.y); return mine().filter(u => live(u) && u.men.some(m => { const s = toScreen(m.x, m.h + 1, m.z); return s && s[0] > x0 && s[0] < x1 && s[1] > y0 && s[1] < y1; })); };
const showBox = (a, b) => { const e = $('box'); e.hidden = !a; if (a) Object.assign(e.style, { left: Math.min(a.x, b.x) + 'px', top: Math.min(a.y, b.y) + 'px', width: Math.abs(a.x - b.x) + 'px', height: Math.abs(a.y - b.y) + 'px' }); };
function choosePick(u, add) {
  const now = performance.now(), dbl = lastTap.u === u && now - lastTap.t < 350; lastTap = { u, t: now };
  if (dbl) only(...mine().filter(v => live(v) && v.type === u.type)); else if (add) S.has(u) ? S.delete(u) : S.add(u); else only(u);
}
cv.addEventListener('pointerdown', e => {
  if (state !== 'play') return; mode(e.pointerType !== 'mouse'); cv.setPointerCapture(e.pointerId); const p = { x: e.clientX, y: e.clientY }; P.set(e.pointerId, p); tween = null; plan = null; showBox();
  if (P.size > 1) { clearTimeout(g0 && g0.hold); g0 = { kind: 'pinch' }; return; }
  const us = picked(), G = g0 = { a: { ...p }, moved: false, add: e.shiftKey || e.ctrlKey || e.metaKey || multi, shift: e.shiftKey };
  if (!touch) G.kind = e.button === 2 ? 'order' : e.button === 1 ? 'turn' : 'box';
  else { G.kind = lineMode && us.length ? 'line' : multi ? 'box' : 'pan';
    if (G.kind === 'pan' && us.length) G.hold = setTimeout(() => { if (g0 === G && !G.moved) { G.kind = 'line'; G.from = ground(p.x, p.y); if (G.from) ping(G.from.x, G.from.z); tell('拖曳拉出陣線，放開就會排好。', 3); } }, 320); }
  if (e.button === 1) e.preventDefault(); if (G.kind === 'order' || G.kind === 'line') G.from = ground(p.x, p.y);
});
cv.addEventListener('pointermove', e => {
  if (e.pointerType === 'mouse') mouse = { x: e.clientX, y: e.clientY };
  const p = P.get(e.pointerId); if (!p || !g0) return; const dx = e.clientX - p.x, dy = e.clientY - p.y, now = { x: e.clientX, y: e.clientY };
  if (g0.kind === 'pinch') {
    const o = [...P.values()].find(q => q !== p); if (o) { const d0 = Math.hypot(p.x - o.x, p.y - o.y), a0 = Math.atan2(p.y - o.y, p.x - o.x), d1 = Math.hypot(now.x - o.x, now.y - o.y), a1 = Math.atan2(now.y - o.y, now.x - o.x); if (d1 > 10) { C.d *= d0 / d1; C.yaw += angDiff(a1 - a0); } }
  } else {
    if (!g0.moved && Math.hypot(now.x - g0.a.x, now.y - g0.a.y) < (touch ? 9 : 5)) return; g0.moved = true;
    if (g0.kind === 'box') showBox(g0.a, now);
    else if (g0.kind === 'turn') turnBy(dx, dy);
    else if (g0.kind === 'pan') { const k = 2 * Math.tan(cam.fov * Math.PI / 360) * C.d / innerHeight, fx = dx * k, fz = dy * k / Math.sin(pitch()), c = Math.cos(C.yaw), s = Math.sin(C.yaw); C.x -= fx * c + fz * s; C.z -= -fx * s + fz * c; }
    else if (g0.from) { const b = ground(now.x, now.y), us = picked(); plan = b && us.length ? layLine(us, g0.from, b) : null; }
  }
  Object.assign(p, now);
});
const up = e => {
  if (!P.delete(e.pointerId) || !g0) return; const g = g0; clearTimeout(g.hold); if (P.size) return; g0 = null; showBox();
  if (e.type === 'pointercancel' || w.over || state !== 'play') { plan = null; return; }
  const us = picked(), at = { x: e.clientX, y: e.clientY };
  if (g.moved) {
    if (g.kind === 'box') { const hit = boxed(g.a, at); if (!g.add) S.clear(); hit.forEach(u => S.add(u)); } else if (plan) applyLine();
    ui(); return;
  }
  if (g.kind === 'turn' || g.kind === 'pinch') return;
  const u = pick(at.x, at.y), order = () => { if (u && u.side) goAttack(us, u); else { const p = ground(at.x, at.y); if (p) goMove(us, p.x, p.z, g.shift); } };
  if (g.kind === 'order') us.length ? order() : tell('先用左鍵選部隊，再按右鍵下令。', 3);
  else if (u && u.side === 0) choosePick(u, g.add);
  else if (!touch) { if (!g.add) S.clear(); }
  else if (us.length) order(); else tell('先點一支部隊，再點要去的地方。', 3);
  ui();
};
cv.addEventListener('pointerup', up); cv.addEventListener('pointercancel', up); document.addEventListener('contextmenu', e => e.preventDefault()); cv.addEventListener('pointerleave', () => { mouse = null; });
cv.addEventListener('wheel', e => { e.preventDefault(); if (state !== 'play') return; tween = null; const p = ground(e.clientX, e.clientY), d0 = C.d; C.d = clamp(C.d * Math.exp(clamp(e.deltaY, -120, 120) * .0016), NEAR, REACH.d); if (p) { const k = 1 - C.d / d0; C.x += (p.x - C.x) * k; C.z += (p.z - C.z) * k; } }, { passive: false });
const keys = {}, goTo = u => fly({ x: u.cx, z: u.cz + 4, d: 55, yaw: C.yaw, tilt: C.tilt }, .5); let lastNum = { t: 0 };
addEventListener('keydown', e => {
  if (state !== 'play') return; const btn = e.target.tagName === 'BUTTON' && e.target.matches(':focus-visible');
  if ((e.ctrlKey || e.metaKey) && e.code === 'KeyA') { e.preventDefault(); only(...mine().filter(live)); ui(); return; }
  if (e.ctrlKey || e.metaKey || e.altKey) return; keys[e.code] = 1; if (/^Arrow/.test(e.code)) e.preventDefault(); if (e.repeat) return;
  if ((e.code === 'Space' && !btn) || e.code === 'KeyP') { e.preventDefault(); $('pause').click(); }
  else if (e.code === 'KeyH' || e.code === 'Backspace') { e.preventDefault(); $('hold').click(); }
  else if (e.code === 'Escape') { plan = null; S.clear(); ui(); }
  else if (/^Digit[1-9]$/.test(e.code)) { const u = mine()[+e.code[5] - 1]; if (!u || !u.men.length) return; const now = performance.now(); if (lastNum.u === u && now - lastNum.t < 400) goTo(u); lastNum = { u, t: now }; if (e.shiftKey) S.has(u) ? S.delete(u) : S.add(u); else only(u); ui(); }
});
addEventListener('keyup', e => keys[e.code] = 0); addEventListener('blur', () => { for (const k in keys) keys[k] = 0; });
$('hud').addEventListener('click', e => { if (e.detail) e.target.closest('button')?.blur(); });

/* ---- 介面 ---- */
const tell = (t, s = 5) => { msg = t; msgT = s; };
$('cards').onclick = e => {
  const b = e.target.closest('button'); if (!b) return; if (b.id === 'all') { const a = mine().filter(live); picked().length === a.length ? S.clear() : only(...a); ui(); return; }
  const u = b.u, now = performance.now(), add = e.shiftKey || e.ctrlKey || e.metaKey || multi; if (lastTap.u === u && now - lastTap.t < 400 && u.men.length) goTo(u); lastTap = { u, t: now }; if (add) S.has(u) ? S.delete(u) : S.add(u); else only(u); ui();
};
$('main').onclick = () => {
  if (!w.sprung) spring(w, true);
  else { attacked = true; for (const u of w.units) if (u.side === 0 && (w.sc.field ? !u.general : !u.T.range) && !u.rout && u.men.length) { u.stand = false; const f = nearestFoe(w, u, true); u.auto = true; if (f) orderAttack(w, u, f); } drum(2); }
  ui();
};
$('hold').onclick = () => { for (const u of picked()) { u.auto = false; u.stand = true; orderHold(u); } ui(); };
$('multi').onclick = () => { multi = !multi; if (multi) { lineMode = false; tell('點隊伍逐一加選，或拖曳框選。', 4); } ui(); };
$('help').onclick = () => { $('keys').hidden = !$('keys').hidden; $('keys').innerHTML = how().map(([a, b]) => `<li><b>${a}</b>${b}</li>`).join(''); };
$('line').onclick = () => { lineMode = !lineMode; if (lineMode) { multi = false; tell('在地面拖出一條線，選取的隊伍會照著排開。', 4); } ui(); };
$('pause').onclick = () => { paused = !paused; ui(); };
$('fast').onclick = () => { rate = rate === 1 ? 2 : rate === 2 ? .5 : 1; ui(); };
$('again').onclick = () => begin(); $('menu').onclick = () => menu();
const save = () => window.claude?.hot?.snapshot?.(() => ({ sound, quality, pick: { ...pick3 } }));
$('qual').onclick = () => { quality = quality === 'high' ? 'low' : 'high'; applyQuality(); try { localStorage.setItem('zhanguo.quality', quality); } catch { /* 沙箱裡可能不給存 */ } save(); };
$('snd').onclick = () => { sound = !sound; $('snd').textContent = '音效：' + (sound ? '開' : '關'); save(); };
let acts = [];
function panel(h, p, list, btns, setup, army) {
  $('ph').textContent = h; $('ph').className = setup ? 'small' : ''; $('pp').textContent = p; $('pp').hidden = !p; $('pl').innerHTML = (list || []).map(([a, b]) => `<li><b>${a}</b>${b}</li>`).join(''); $('pl').hidden = !list; $('setup').hidden = !setup || !!army; $('army').hidden = !army;
  acts = btns.map(b => b[1]); $('btns').innerHTML = btns.map((b, i) => `<button data-i="${i}" class="${i ? '' : 'go'}">${b[0]}</button>`).join(''); $('panel').className = setup ? 'set' : ''; $('panel').hidden = false; $('top').hidden = $('hud').hidden = true;
}
$('btns').onclick = e => { const b = e.target.closest('button'); if (b) { audio(); acts[b.dataset.i](); } };
const how = () => touch ? [['點隊伍', '選取；「多選」可加選、框選'], ['點地面、敵軍', '移動，或進攻'], ['長按後拖曳', '拉出陣線的寬度和朝向'], ['拖曳、雙指', '移動視角，縮放和旋轉']]
  : [['左鍵、拖框', '選取部隊，Shift 加選，Ctrl+A 全選'], ['右鍵', '移動或進攻，Shift 排多個目的地'], ['右鍵拖曳', '拉出陣線的寬度和朝向'], ['WASD、QE', '移動、旋轉視角，滾輪縮放，中鍵轉動'], ['1–9', '選隊伍，連按兩下飛過去'], ['空白鍵、H', '暫停，固守']];
function load(sc) { C.tilt = 0; scen = sc; state = 'title'; paused = false; tween = null; build(); }
function menu() { load(MALING); Object.assign(C, cam.aspect < .8 ? { x: 2, z: -62, d: 74, yaw: .55 } : { x: 2, z: -66, d: 62, yaw: .55 }); panel('戰國', '', how(), [['自由會戰', setup], ['馬陵之戰', story]]); $('note').hidden = false; }
function story() { panel('馬陵之戰', '公元前 341 年，魏將龐涓率精銳日夜追趕齊軍，黃昏時走進馬陵山道。你指揮孫臏埋伏在兩側的齊軍。等他們走得夠深，再下令放箭。', null, [['開始埋伏', begin], ['返回', menu]]); }
function setup() { panel('自由會戰', '', null, [['開戰', begin], ['編制部隊', army], ['返回', menu]], true); $('note').hidden = true; choose(); }
/* 我方編制：自己配過就用自己的，否則用預設編制。muster 照目前的選擇重新排出兩軍。 */
const myArmy = () => pick3.army || autoPicks(pick3.a, pick3.budget);
function muster() { const mine = myArmy(); load(fieldScenario(pick3.a, pick3.b, pick3.map, { budget: pick3.budget, picks: [mine, null] })); return mine; }
let lastPick = null;
function army() { panel('編制部隊', '', null, [['完成', setup], ['預設編制', () => { pick3.army = null; lastPick = null; enlist(); }]], true, true); $('note').hidden = true; enlist(); }
function enlist() {
  const mine = muster(), left = pick3.budget - armyCost(mine), n = Object.values(mine).reduce((a, b) => a + b, 0), S = STATES[pick3.a]; save();
  Object.assign(C, { tilt: 0, x: 0, z: Math.min(...w.men.filter(m => m.u.side === 0).map(m => m.z)) + (cam.aspect < .8 ? 112 : 90), d: cam.aspect < .8 ? 150 : 100, yaw: 0 });      // 鏡頭對著陣後，讓整支軍隊落在面板上方
  $('am').innerHTML = `剩 <b>${left.toLocaleString()} 金</b>，已編 <b>${n}／${MAX_UNITS}</b> 隊。${S.general}的主將隊不花錢${S.extra ? '，另有一隊不花錢的後戟' : ''}。`;
  $('ar').innerHTML = roster(pick3.a).map(t => { const T = TYPES[t], c = mine[t] || 0;
    return `<b class="${t === S.elite ? 'on' : ''}">${T.name}</b><span>${COST[t][0]} 金・${unitSize(t)} ${T.big ? '車' : T.cav ? '騎' : '人'}</span><button data-t="${t}" data-d="-1" aria-label="減一隊${T.name}" ${c ? '' : 'disabled'}>−</button><output>${c}</output><button data-t="${t}" data-d="1" aria-label="加一隊${T.name}" ${n < MAX_UNITS && COST[t][0] <= left ? '' : 'disabled'}>＋</button>`; }).join('');
  $('ad').innerHTML = lastPick ? `<b>${TYPES[lastPick].name}</b>　${DESC[lastPick]}` : '點加減號配兵。開戰後步兵排前、弓弩在後、車騎在兩翼，佈陣可以再調。';
}
$('ar').onclick = e => { const b = e.target.closest('button'); if (!b || b.disabled) return; audio(); const t = b.dataset.t, mine = { ...myArmy() }; mine[t] = Math.max(0, (mine[t] || 0) + +b.dataset.d); pick3.army = mine; lastPick = t; enlist(); };
const WOOD_TEXT = '樹林走得進去：車騎慢一半、衝鋒打折，步兵稍慢，射進去的箭擋掉四成多。';
function choose() {
  const { a, b, map } = pick3, A = STATES[a], B = STATES[b], mine = muster(); save();
  const u = w.units.find(u => u.side === 0 && u.type === A.elite) || w.units.find(u => u.side === 0), cav = u.T.cav, yaw = Math.PI + .55, k = cam.aspect < .8 ? 9 : 5; Object.assign(C, { tilt: 0, x: u.cx + Math.sin(yaw) * k, z: u.cz + Math.cos(yaw) * k, d: cav ? 34 : 27, yaw });
  const row = (id, cur, off) => { $(id).innerHTML = Object.entries(STATES).map(([k, S]) => `<button data-k="${k}" style="--c:${PAL[k].ui}" aria-pressed="${k === cur}" aria-label="${S.name}" ${k === off ? 'disabled' : ''}>${S.name}</button>`).join(''); };
  row('pa', a, null); row('pb', b, a); $('pm').innerHTML = Object.entries(FIELDS).map(([k, F]) => `<button data-k="${k}" aria-pressed="${k === map}">${F.name}</button>`).join('');
  $('pg').innerHTML = BUDGETS.map(v => `<button data-k="${v}" aria-pressed="${v === pick3.budget}">${v.toLocaleString()} 金</button>`).join('');
  $('tg').textContent = (Object.keys(mine).filter(t => mine[t]).map(t => `${TYPES[t].name} ${mine[t]}`).join('、') || '只帶主將隊') + `。花了 ${armyCost(mine).toLocaleString()} 金，敵軍用同樣的軍費。`;
  $('ta').innerHTML = `<b>${A.trait}</b>${A.text}`; $('tb').innerHTML = `<b>${B.trait}</b>${B.text}`; $('tm').textContent = FIELDS[map].text + WOOD_TEXT;
}
$('setup').onclick = e => { const k = e.target.dataset.k; if (!k) return; const id = e.target.parentNode.id; if (id === 'pa') { if (k === pick3.b) pick3.b = pick3.a; if (k !== pick3.a) pick3.army = null; pick3.a = k; } else if (id === 'pb') pick3.b = k; else if (id === 'pg') { pick3.budget = +k; if (pick3.army && armyCost(pick3.army) > pick3.budget) pick3.army = null; } else pick3.map = k; choose(); };
function begin() { multi = lineMode = false; $('keys').hidden = true; if (state !== 'title') build(); state = 'play'; paused = false; attacked = false; $('panel').hidden = true; $('top').hidden = $('hud').hidden = false; fly(view(), 2); if (w.sc.field) { drum(2); tell(`${w.sc.names[1]}軍開始推進。先佈陣，或直接全軍出擊。`, 7); } else tell('魏軍正沿山道走來。先別動，他們還沒發現你。', 6); ui(); }
function finish() {
  state = 'end'; const r = battleResult(w), tot = w.total, lost = w.log.kills[1], f = lost / tot[0], win = r.winner === 0, F = w.sc.field, [A, B] = w.sc.names, pj = r.armies[1].some(u => u.generalAlive === false), mg = r.armies[0].some(u => u.generalAlive === false), eg = w.units.find(u => u.side && u.general).general;
  const text = F ? (win ? `${B}軍潰敗` + (pj ? `，${eg}戰死。` : `，${eg}帶殘兵退走。`) : `${A}軍撐不住了。` + (mg ? '主將陣亡後，全軍士氣大跌。' : '試試先用弩兵消耗，再讓騎兵或戰車繞到側面。'))
    : !win ? (r.trapped < 150 ? '魏軍還沒走深，埋伏就發動了。下次等更多人入伏再放箭。' : '入伏的人夠多，但防線被衝垮了。下次派近戰部隊擋在弩兵前面，或早點全軍出擊。') : pj ? '龐涓戰死馬陵。《史記》記他臨死前說：「遂成豎子之名！」' : '魏軍潰散，但龐涓趁亂逃脫了。';
  const L = [[A + '軍陣亡', `${lost} / ${tot[0]} 人`], [B + '軍陣亡', `${w.log.kills[0]} / ${tot[1]} 人`], ['箭矢命中', `雙方共 ${w.log.shots} 發，中 ${w.log.hits} 發`], ['用時', `${Math.floor(r.seconds / 60)} 分 ${r.seconds % 60} 秒`]]; if (!F) L.unshift(['放箭時入伏', `${r.trapped} / ${tot[1]} 人`]);
  panel(!win ? '敗退' : f < .38 ? '大勝' : f < .58 ? '得勝' : '慘勝', text, L, [['再打一次', begin], F ? ['換國家或地圖', setup] : ['主選單', menu]]); drum(win ? 3 : 1);
}
function ui() {
  const SP = w.sprung, F = w.sc.field, [A, B] = w.sc.names, mer = s => w.units.some(u => u.side === s && u.state === 'qin') ? ` <i>軍功 +${Math.floor(Math.min(10, w.merit[s] / 8))}</i>` : '', wei = w.alive ? w.alive[1] : w.total[1], qi = w.alive ? w.alive[0] : w.total[0], head = w.units.find(u => u.general === '龐涓');
  $('main').textContent = SP ? '全軍出擊' : '放箭'; $('hold').disabled = $('line').disabled = !picked().length; $('multi').setAttribute('aria-pressed', multi);
  $('line').setAttribute('aria-pressed', lineMode); $('pause').setAttribute('aria-pressed', paused); $('pause').textContent = paused ? '繼續' : '暫停'; $('fast').setAttribute('aria-pressed', rate !== 1); $('fast').textContent = rate + ' 倍速'; $('again').hidden = $('menu').hidden = $('help').hidden = $('qual').hidden = !paused; if (!paused) $('keys').hidden = true; info();
  $('ml').innerHTML = SP ? `${A} ${qi}${mer(0)}` : `已入伏 ${w.trapped} 人`; $('mr').innerHTML = SP ? `${mer(1)} ${wei} ${B}` : `<i>魏軍共 ${w.total[1]} 人</i>`;
  $('mb').style.width = (SP ? qi / Math.max(1, qi + wei) : w.trapped / w.total[1]) * 100 + '%'; $('mb').style.background = SP ? '#' + PAL[w.sc.states[0]].cloth.toString(16).padStart(6, '0') : ''; $('bar').style.background = SP ? '#' + PAL[w.sc.states[1]].cloth.toString(16).padStart(6, '0') : '';
  let t = msgT > 0 ? msg : null;
  if (!t) { if (paused) t = '暫停中，可以照常下令。'; else if (F) t = null; else if (!SP) t = head.cz > 22 ? '龐涓快到白樹下了，再往前就會撞見堵口的戟兵！' : w.trapped > w.total[1] * .12 ? '前鋒已經入谷，後隊還在外面。再等等？' : '魏軍正沿山道走來。先別動，他們還沒發現你。'; else if (!attacked && w.units.some(u => u.side && u.wait <= 0 && !u.rout && u.men.length)) t = '魏軍開始反撲。按「全軍出擊」，或自己派兵擋住他們。'; }
  $('say').hidden = !t; if (t && $('say').textContent !== t) $('say').textContent = t;
  for (const c of cards) { const u = c.u, n = u.men.length; c.setAttribute('aria-pressed', S.has(u)); c.classList.toggle('out', u.rout || !n); c.children[2].textContent = !n ? '離場' : u.rout ? '潰逃' : u.hidden ? `埋伏 ${n}` : u.morale < PACE.waver ? `動搖 ${n}` : u.busy > 2 ? `交戰 ${n}` : u.T.range && u.ammo <= 0 ? `箭盡 ${n}` : wood(u.cx, u.cz) > .5 ? `林中 ${n}` : n; c.children[3].style.width = (n ? u.morale : 0) + '%'; }
}
const DESC = { ji: '長戟剋騎兵和戰車，正面架得住衝鋒，觸及長。怕刀兵近身。', dao: '持刀近戰，剋槍矛步兵，觸及短。怕騎兵。', dun: '大盾擋箭，頂得住正面，殺傷低。怕騎兵。', nu: '遠程主力，近戰很弱。被近身纏住就放不了箭，怕騎兵。', jiji: '持劍，攻擊犀利，剋槍矛步兵；落下風容易潰散。', wuzu: '重甲持盾執戟，不易潰散，剋騎兵。', ruishi: '輕甲長劍，剋槍矛步兵，斬首累積軍功。', xijia: '甲堅盾厚持劍，適合頂正面。', jinnu: '射程最遠，怕近身、怕騎兵。', beidi: '衝鋒最猛，不易潰散。剋刀兵和弩兵，怕槍矛。', qishe: '邊跑邊射，會自動拉開距離。', che: '衝鋒能同時打倒多人。剋刀兵和弩兵，怕槍矛。', qi: '機動快，剋刀兵和弩兵，別正面衝槍矛。' };
function info() {
  const us = picked(), u = hoverU && hoverU.men.length ? hoverU : us[us.length - 1], e = $('info'); if (!u) { e.hidden = true; return; } e.hidden = false; const T = u.T, n = u.men.length;
  const h = `<h2 style="background:${PAL[u.state].ui}">${w.sc.names[u.side]} ${u.name}<span>${n} / ${u.n0}</span></h2><p>${u.general ? '親衛重甲耐打，主將還在就幾乎不退。主將陣亡，全軍士氣大跌。' : DESC[u.type]}</p><dl>` + [['攻擊', T.atk], ['防禦', T.def], ['減傷', Math.round(T.armor * 100) + '%'], ['速度', T.speed], ...(T.range ? [['射程', T.range], ['箭', Math.max(0, u.ammo)]] : []), ['士氣', Math.round(u.morale)], ['招募', COST[u.type][0]], ['維護', COST[u.type][1]]].map(([a, b]) => `<div><dt>${a}</dt><dd>${b}</dd></div>`).join('') + '</dl>' + (us.length > 1 && u !== hoverU ? `<p>共選取 ${us.length} 隊</p>` : '');
  if (e.h !== h) { e.h = h; e.innerHTML = h; }
}
const SWORD = `url("data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="32" height="32"><g stroke="#1b0f0e" stroke-width="1.2" stroke-linejoin="round"><path d="M2 2l5 1 14 15-3 3L3 7z" fill="#ff5a3c"/><path d="M14 23l9-9 2 2-3.500 3.500 6 6-3 3-6-6L16 25z" fill="#f7ecd6"/></g></svg>')}") 2 2, crosshair`;
function hover() { hoverU = mouse && !P.size && state === 'play' ? pick(mouse.x, mouse.y) : null; cv.style.cursor = !hoverU ? '' : hoverU.side ? (S.size ? SWORD : 'help') : 'pointer'; }
function drawTags() {
  const topH = $('top').hidden ? 0 : $('meter').getBoundingClientRect().bottom;
  w.units.forEach((u, i) => {
    const e = tags[i], n = u.men.length; if (!n || state !== 'play') { e.style.display = 'none'; return; }
    const s = toScreen(u.cx, height(u.cx, u.cz) + mix(3.2, 7.4, near()), u.cz); if (!s || s[0] < -30 || s[0] > innerWidth + 30 || s[1] < topH + 16 || s[1] > innerHeight) { e.style.display = 'none'; return; }
    e.style.display = ''; e.style.transform = `translate(${s[0].toFixed(1)}px,${s[1].toFixed(1)}px) translate(-50%,-100%)`; const t = u.name + (u.rout ? ' 潰逃' : u.morale < PACE.waver ? ` 動搖 ${n}` : ' ' + n); if (e.t !== t) { e.t = t; e.firstChild.textContent = t; } e.lastChild.style.width = u.morale + '%'; e.className = 'tag' + (u.rout ? ' out' : '') + (S.has(u) ? ' sel' : u === hoverU ? ' hov' : '');
  });
}

/* ---- 聲音 ---- */
let ac = null, noise = null, clashT = 0;
function audio() { if (ac) return; try { ac = new (window.AudioContext || window.webkitAudioContext)(); noise = ac.createBuffer(1, ac.sampleRate, ac.sampleRate); const d = noise.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; } catch { ac = null; } }
function hiss(f, q, vol, len, at = 0) { if (!ac || !sound) return; const s = ac.createBufferSource(), b = ac.createBiquadFilter(), g = ac.createGain(), t = ac.currentTime + at; s.buffer = noise; b.type = 'bandpass'; b.frequency.setValueAtTime(f, t); b.frequency.exponentialRampToValueAtTime(f * .45, t + len); b.Q.value = q; g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(.001, t + len); s.connect(b).connect(g).connect(ac.destination); s.start(t, Math.random() * .5, len); }
function drum(n) { if (!ac || !sound) return; for (let i = 0; i < n; i++) { const o = ac.createOscillator(), g = ac.createGain(), t = ac.currentTime + i * .42; o.frequency.setValueAtTime(105, t); o.frequency.exponentialRampToValueAtTime(42, t + .3); g.gain.setValueAtTime(.7, t); g.gain.exponentialRampToValueAtTime(.001, t + .55); o.connect(g).connect(ac.destination); o.start(t); o.stop(t + .6); } }

/* ---- 每幀 ---- */
function events() {
  let shots = 0, hits = 0;
  for (const e of w.events) {
    if (e.k === 'shot') shots++;
    else if (e.k === 'hit' || e.k === 'block') { hits++; if (sparks.length < 80) sparks.push({ x: e.x, y: e.h + 1.4, z: e.z, l: 1 }); }
    else if (e.k === 'stick') { const r = e.r, k = stuckN++ % 320; aim(stuck, k, r.x, r.h + .32, r.z, r.x - r.x0, -14, r.z - r.z0); stuck.count = Math.min(320, stuckN); stuck.instanceMatrix.needsUpdate = true; }
    else if (e.k === 'spring') { drum(3); flame.visible = !w.sc.field; tell(e.order ? '萬弩齊發！魏軍亂了陣腳。' : '伏兵被發現了，魏軍搶先反應！', 6); }
    else if (e.k === 'rout') tell(`${w.sc.names[e.u.side]}軍${e.u.name}潰逃了！`, 3.5);
    else if (e.k === 'rally') { tell(`${w.sc.names[e.u.side]}軍${e.u.name}重整隊伍，回來了！`, 4); if (!e.u.side) drum(1); }
    else if (e.k === 'general') { tell(`${e.u.general}陣亡，${w.sc.names[e.u.side]}軍士氣大跌！`, 6); drum(2); }
  }
  w.events.length = 0; if (shots) hiss(1900, .8, Math.min(.35, .05 + shots * .02), .35); if (hits && time - clashT > .09) { clashT = time; hiss(3600 + Math.random() * 2500, 5, .16, .09); }
}
function draw(al, dt) {
  ANIM_TIME.value = time;
  let nb = 0, nt = 0; const tp = torch.geometry.attributes.position.array, hp = halo.geometry.attributes.position.array;
  for (const m of all) {
    if (m.done) continue; const e = m.I.instanceMatrix.array, o = m.i * 16, A = m.I.geometry.attributes.aAnim.array, q = m.i * 4;
    if (m.gone) { e.fill(0, o, o + 16); m.done = true; continue; }
    const x = m.px + (m.x - m.px) * al, z = m.pz + (m.z - m.pz) * al; let h = m.ph + (m.h - m.ph) * al, f = 0;
    if (m.dead) { m.fall = Math.min(1, (m.fall || 0) + dt * 2.6); f = m.fall * m.fall * (m.off > .5 ? 1.5 : -1.5); h += m.fall * (m.u.T.cav ? .1 : .22); if (m.fall === 1) m.done = true; A[q + 1] = 0; A[q + 2] = 0; A[q + 3] = 0; }
    else {
      const run = Math.min(1, m.v / 2.2); A[q] = m.walk + m.off * 6; A[q + 1] = run * (m.u.T.cav ? -.62 : .62); A[q + 2] = m.swing;
      if (m.swing > .4) m.aimT = w.t + 3.5; m.gd = (m.gd || 0) + ((m.foe || m.aimT > w.t ? 1 : 0) - (m.gd || 0)) * Math.min(1, dt * 6); A[q + 3] = m.gd;       // 戒備：眼前有敵人，或剛放過箭
      if (nb < CROWD) lay(blob, nb++, x + .55, z - .12, height(x + .55, z - .12), m.u.T.big ? 3.6 : m.u.T.cav ? 1.9 : 1.15, m.u.T.big ? 2.2 : m.u.T.cav ? .8 : .5);
      if (w.sc.torch && m.u.side && m.id % 4 === 0 && nt < 90) { const c = Math.cos(m.a), s = Math.sin(m.a), y = h + (m.u.T.cav ? 3.3 : 2.6); tp[nt * 3] = hp[nt * 3] = x + c * .5 + s * .4; tp[nt * 3 + 1] = hp[nt * 3 + 1] = y + Math.sin(time * 11 + m.id) * .06; tp[nt * 3 + 2] = hp[nt * 3 + 2] = z + s * .5 - c * .4; hp[nt * 3 + 1] -= 1.2; nt++; }
    }
    const c = Math.cos(m.a), s = Math.sin(m.a), cf = Math.cos(f), sf = Math.sin(f), k = 1.12 * (m.lead ? 1.12 : 1);
    e[o] = c * cf * k; e[o + 1] = sf * k; e[o + 2] = s * cf * k; e[o + 3] = 0; e[o + 4] = -c * sf * k; e[o + 5] = cf * k; e[o + 6] = -s * sf * k; e[o + 7] = 0; e[o + 8] = -s * k; e[o + 9] = 0; e[o + 10] = c * k; e[o + 11] = 0; e[o + 12] = x; e[o + 13] = h; e[o + 14] = z; e[o + 15] = 1;
  }
  for (const I of meshes) { I.instanceMatrix.needsUpdate = true; I.geometry.attributes.aAnim.needsUpdate = true; }
  blob.count = nb; blob.instanceMatrix.needsUpdate = true; [torch, halo].forEach(p => { p.geometry.setDrawRange(0, nt); p.geometry.attributes.position.needsUpdate = true; });
  let n = 0, nd = 0, nh = 0; const us = state === 'play' ? picked() : [];
  for (const u of us) { const r = u.T.big ? 3.4 : u.T.cav ? 1.7 : 1.05; for (const m of u.men) if (n < CROWD) lay(rings, n++, m.x, m.z, m.h, r, r, .13); } rings.count = n; rings.instanceMatrix.needsUpdate = true;
  n = 0; const ghost = (u, x, z, a, f) => { const k = u.T.big ? 3 : 1.1, N = u.men.length; for (let i = 0; i < N && n < CROWD; i++) { const [p, q] = slotPos(i, N, x, z, a, f, u.T.gap); lay(goals, n++, p, q, height(p, q), k, k, .16); } };
  const trail = (x0, z0, x1, z1, red) => { const L = Math.hypot(x1 - x0, z1 - z0), c = Math.floor(L / 3.2); for (let i = 1; i < c; i++) { const x = x0 + (x1 - x0) * i / c, z = z0 + (z1 - z0) * i / c; if (red ? nh < 400 : nd < 400) lay(red ? hotDots : dots, red ? nh++ : nd++, x, z, height(x, z), .42, .42, .2); } };
  if (plan) for (const o of plan) ghost(o.u, o.x, o.z, o.a, o.f);
  for (const u of us) { if (u.goal && !u.kiting) { if (!plan) ghost(u, u.goal.x, u.goal.z, u.a, u.files); trail(u.cx, u.cz, u.goal.x, u.goal.z); let p = u.goal; for (const q of u.queue || []) { trail(p.x, p.z, q.x, q.z); p = q; } } else if (u.foe && u.busy < 3) trail(u.cx, u.cz, u.foe.cx, u.foe.cz, true); }
  pings = pings.filter(p => (p.t += dt * 1.8) < 1); for (const p of pings) for (let i = 0; i < 20; i++) { const a = i / 20 * Math.PI * 2, r = 1 + p.t * 5, x = p.x + Math.cos(a) * r, z = p.z + Math.sin(a) * r; if (p.hot ? nh < 400 : nd < 400) lay(p.hot ? hotDots : dots, p.hot ? nh++ : nd++, x, z, height(x, z), .5 * (1 - p.t), .5 * (1 - p.t), .22); }
  dots.count = nd; hotDots.count = nh; dots.instanceMatrix.needsUpdate = hotDots.instanceMatrix.needsUpdate = true; goals.count = n; goals.instanceMatrix.needsUpdate = true;
  n = 0; for (const r of w.arrows) { if (n >= 340) break; const p = clamp((r.t + al * DT) / r.T, 0, 1), y = r.h0 + (r.h - r.h0) * p + r.arc * 4 * p * (1 - p); aim(bolts, n++, r.x0 + (r.x - r.x0) * p, y, r.z0 + (r.z - r.z0) * p, r.x - r.x0, r.h - r.h0 + r.arc * 4 * (1 - 2 * p), r.z - r.z0); } bolts.count = n; bolts.instanceMatrix.needsUpdate = true;
  sparks = sparks.filter(s => (s.l -= dt * 6) > 0); const sp = sparkP.geometry.attributes.position.array; sparks.forEach((s, i) => { sp[i * 3] = s.x; sp[i * 3 + 1] = s.y; sp[i * 3 + 2] = s.z; }); sparkP.geometry.setDrawRange(0, sparks.length); sparkP.geometry.attributes.position.needsUpdate = true;
  for (const f of flags) { const u = f.u; f.visible = u.men.length > 0 && !u.rout; if (f.visible) { const m = u.men[Math.min(u.men.length - 1, Math.floor(u.files / 2))]; f.position.set(m.px + (m.x - m.px) * al, m.h, m.pz + (m.z - m.pz) * al); f.rotation.y = C.yaw + Math.sin(time * 1.7 + u.cx) * .22; } }
  if (flame.visible) { const k = 6 + Math.sin(time * 13) * .5 + Math.sin(time * 7.3) * .5; flame.scale.set(k, k * 1.3, 1); fire.position.set(TX - 1.4, TH + 3, TZ - 1.5); fire.intensity = 1.9 + Math.sin(time * 11) * .25; }
}
function frame(t) {
  requestAnimationFrame(frame); const d = Math.min(.1, (t - last) / 1000 || 0); last = t; time += d;
  if (tween) { tween.t = Math.min(1, tween.t + d / tween.s); const k = smooth(0, 1, tween.t); for (const p of ['x', 'z', 'd', 'yaw', 'tilt']) C[p] = tween.from[p] + (tween.to[p] - tween.from[p]) * k; if (tween.t === 1) tween = null; }
  else if (state === 'title' && !still) C.yaw += Math.cos(time * .25) * .0009;
  if (state === 'play') { const v = C.d * d * (keys.ShiftLeft || keys.ShiftRight ? 1.8 : .9), c = Math.cos(C.yaw), s = Math.sin(C.yaw), mx = (keys.KeyD || keys.ArrowRight || 0) - (keys.KeyA || keys.ArrowLeft || 0), mz = (keys.KeyS || keys.ArrowDown || 0) - (keys.KeyW || keys.ArrowUp || 0); C.x += (mx * c + mz * s) * v; C.z += (-mx * s + mz * c) * v; C.yaw += ((keys.KeyQ || 0) - (keys.KeyE || 0)) * d * 1.4; }
  if (state !== 'title' && !paused) { acc = Math.min(.2, acc + d * (state === 'play' ? rate : 1)); while (acc >= DT) { step(w); acc -= DT; } events(); if (w.over && state === 'play') { w.end ??= time; if (time - w.end > 2.2) finish(); } }
  if (msgT > 0) msgT -= d; if ((uiT += d) > .1) { uiT = 0; hover(); if (state === 'play') ui(); }
  setCam(); draw(paused || state === 'title' ? 1 : acc / DT, d); drawTags(); R.render(scene, cam);
}
if (location.search.includes('debug')) window.__game = { C, R, S, scene, cam, sun, get w() { return w; }, get env() { return env; }, state: () => state, get busy() { return !!tween; } };   // 只給 tools/shots.js 用
const start = d => {
  if (d && d.sound === false) { sound = false; $('snd').textContent = '音效：關'; }
  let q = null; try { q = localStorage.getItem('zhanguo.quality'); } catch { /* 沒有本機儲存就用預設 */ } q ||= d && d.quality; if (q === 'high' || q === 'low') quality = q; applyQuality(); if (d && d.pick && STATES[d.pick.a] && STATES[d.pick.b] && FIELDS[d.pick.map]) { const p = d.pick, r = roster(p.a), ok = p.army && typeof p.army === 'object' && Object.entries(p.army).every(([t, n]) => r.includes(t) && Number.isInteger(n) && n >= 0) && Object.values(p.army).reduce((s, n) => s + n, 0) <= MAX_UNITS;
    Object.assign(pick3, { a: p.a, b: p.b, map: p.map, budget: BUDGETS.includes(p.budget) ? p.budget : BUDGETS[1], army: null }); if (ok && armyCost(p.army) <= pick3.budget) pick3.army = p.army; }
  size(); addEventListener('resize', size); menu(); $('load').remove(); requestAnimationFrame(frame);
};
const boot = () => window.claude?.hot?.ready ? window.claude.hot.ready(start) : start(window.claude?.hot?.data ?? {});
/* 等書法字型載入再畫旗子，最多等 2.5 秒 */
Promise.race([document.fonts.load('900 88px "Noto Serif TC"', '秦楚齊燕趙魏韓白項樂李吳暴田龐涓死于此樹之下'), new Promise(r => setTimeout(r, 2500))]).then(boot, boot);
}
