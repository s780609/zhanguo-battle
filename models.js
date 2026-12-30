/* 低多邊形模型：全部用方塊和圓柱拼成，正面朝 +x，單位公尺 */
/* 七國配色。ui 是名牌底色 */
const PAL = {
  qin:  { cloth: 0x3b3b4a, dark: 0x1e1e28, plate: 0x5a4a3c, trim: 0xc8452e, ui: '#30303c' },
  chu:  { cloth: 0x2f9a62, dark: 0x1a5236, plate: 0x4a3f2c, trim: 0xe8c25a, ui: '#1f7a4a' },
  qi:   { cloth: 0x6a63dd, dark: 0x3a3590, plate: 0x4a3a34, trim: 0xf0d08a, ui: '#5a56c9' },
  yan:  { cloth: 0x2f86cc, dark: 0x1a4a78, plate: 0x46403c, trim: 0xf2ead8, ui: '#1f6aa8' },
  zhao: { cloth: 0xdd9f1e, dark: 0x8a5a10, plate: 0x4a3a2c, trim: 0x7c2014, ui: '#956506' },
  wei:  { cloth: 0xd2422a, dark: 0x7c2014, plate: 0x3c2a26, trim: 0xe0a850, ui: '#b32d1c' },
  han:  { cloth: 0xd9d0bb, dark: 0x8d8066, plate: 0x5a4632, trim: 0x2f7f86, ui: '#756a52' },
};
const PART = { body: 0, legL: 1, legR: 2, arm: 3, hoofF: 4, hoofB: 5 };
const SKIN = 0xd9a477, HAIR = 0x1c1514, WOOD = 0x7a5230, BRONZE = 0xd0a850;

function merge(list) {               // [{geo, color, part}] → 單一幾何體
  const P = [], N = [], C = [], A = [], c = new THREE.Color();
  for (const { geo, color, part = 0 } of list) {
    const g = geo.index ? geo.toNonIndexed() : geo; g.computeVertexNormals();
    const p = g.attributes.position.array, n = g.attributes.normal.array; c.set(color);
    for (let i = 0; i < p.length; i += 3) { P.push(p[i], p[i + 1], p[i + 2]); N.push(n[i], n[i + 1], n[i + 2]); C.push(c.r, c.g, c.b); A.push(part); }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(N, 3));
  g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setAttribute('aPart', new THREE.Float32BufferAttribute(A, 1));
  return g;
}
const box = (w, h, d, x, y, z, color, part, rz = 0, ry = 0) => ({ geo: new THREE.BoxGeometry(w, h, d).rotateZ(rz).rotateY(ry).translate(x, y, z), color, part });
const cyl = (r1, r2, h, x, y, z, color, part, seg = 6, rz = 0, rx = 0) => ({ geo: new THREE.CylinderGeometry(r1, r2, h, seg).rotateZ(rz).rotateX(rx).translate(x, y, z), color, part });
const ball = (r, x, y, z, color, part) => ({ geo: new THREE.IcosahedronGeometry(r, 0).translate(x, y, z), color, part });

function man(kind, pal, up = 0, seated = false) {
  const L = [], hide = kind === 'xijia', heavy = kind === 'wuzu' || hide, lead = kind === 'lead', bare = kind === 'ruishi', nomad = kind === 'qishe', fur = kind === 'beidi'; if (hide) pal = { ...pal, plate: 0x6b6a4c };
  if (!seated) L.push(box(.2, .85, .2, 0, .43 + up, -.15, HAIR, 1), box(.2, .85, .2, 0, .43 + up, .15, HAIR, 2), box(.34, .13, .2, .07, .07 + up, -.15, pal.plate, 1), box(.34, .13, .2, .07, .07 + up, .15, pal.plate, 2));
  else L.push(box(.55, .24, .22, .18, .82 + up, -.36, pal.dark), box(.55, .24, .22, .18, .82 + up, .36, pal.dark), box(.2, .5, .2, .38, .5 + up, -.42, HAIR), box(.2, .5, .2, .38, .5 + up, .42, HAIR));
  L.push(cyl(.27, .43, .75, 0, .98 + up, 0, pal.cloth, 0, 7), cyl(.3, .28, .42, 0, 1.38 + up, 0, heavy || lead ? pal.plate : pal.cloth, 0, 7), cyl(.32, .32, .1, 0, 1.13 + up, 0, pal.trim, 0, 7));
  if (kind !== 'nu' && !bare && !nomad) L.push(box(.12, .5, .5, .24, 1.33 + up, 0, pal.plate), box(.1, .5, .5, -.25, 1.33 + up, 0, pal.plate));
  if (heavy || lead) L.push(box(.4, .2, .22, 0, 1.52 + up, -.38, pal.dark), box(.4, .2, .22, 0, 1.52 + up, .38, pal.dark));
  L.push(ball(.2, .02, 1.78 + up, 0, SKIN));
  if (heavy || lead) L.push(cyl(.12, .27, .3, 0, 1.95 + up, 0, lead ? BRONZE : pal.plate, 0, 7), cyl(.03, .1, .34, -.02, 2.22 + up, 0, lead ? 0xffffff : pal.cloth, 0, 5));
  else if (nomad) L.push(cyl(.02, .24, .42, -.03, 2.05 + up, 0, pal.trim, 0, 6), cyl(.26, .26, .1, -.02, 1.86 + up, 0, 0x4a2f1c, 0, 7));
  else if (fur) L.push(cyl(.2, .29, .26, -.02, 1.95 + up, 0, 0xe8e0d0, 0, 7), box(.16, .5, .62, -.2, 1.5 + up, 0, 0xe8e0d0));
  else L.push(box(.32, .16, .34, -.05, 1.93 + up, 0, HAIR), ball(.11, -.06, 2.08 + up, .08, HAIR), box(.36, .07, .37, -.02, 1.86 + up, 0, pal.cloth));
  if (kind === 'ji' || (kind === 'wuzu') || kind === 'qi' || fur || lead) {     // 戟：長桿、前刺、橫刃
    const h = kind === 'ji' ? 3.3 : 2.9, y = kind === 'qi' || fur || lead ? 1.5 : 1.55;
    L.push(cyl(.045, .045, h, .42, y + up, .42, WOOD, 3, 5, -.28), box(.1, .5, .05, .42 + (h / 2 + .2) * .276, y + up + (h / 2 + .2) * .96, .42, 0xe6e2d2, 3, -.28), box(.55, .13, .05, .62 + h / 2 * .276, y + up + h / 2 * .95, .42, 0xe6e2d2, 3, -.28), box(.42, .15, .15, .22, 1.38 + up, .36, pal.cloth, 3));
  }
  if (kind === 'wuzu') L.push(box(.08, 1.05, .7, .42, 1.05, -.24, pal.dark, 0), box(.1, .72, .12, .45, 1.08, -.24, pal.trim, 0));
  if (kind === 'jiji') L.push(box(.95, .1, .05, .72, 1.42, .38, 0xf0ecdc, 3, .5), box(.35, .15, .15, .2, 1.3, .36, pal.cloth, 3), cyl(.36, .36, .07, .42, 1.2, -.28, pal.dark, 0, 8, Math.PI / 2), cyl(.13, .13, .1, .45, 1.2, -.28, BRONZE, 0, 6, Math.PI / 2));
  if (hide) L.push(box(.09, .95, .78, .42, 1.05, -.22, 0x8a8558), cyl(.17, .17, .1, .5, 1.08, -.22, BRONZE, 0, 6, Math.PI / 2), box(.85, .12, .06, .68, 1.4, .4, 0xe6e2d2, 3, .4), box(.35, .16, .16, .2, 1.3, .38, pal.cloth, 3));
  if (bare) L.push(cyl(.29, .29, .3, 0, 1.45, 0, SKIN, 0, 7), box(1.45, .11, .05, .95, 1.5, .1, 0xf0ecdc, 3, .55), box(.5, .15, .15, .25, 1.33, .28, SKIN, 3, 0, .4), box(.5, .15, .15, .25, 1.33, -.22, SKIN, 3, 0, -.45), box(.12, .6, .1, .24, 1.35, 0, pal.trim, 0, .2));
  if (nomad) L.push(box(.05, .62, .08, .74, 1.72 + up, .1, 0x5a2f18, 3, -.35), box(.05, .62, .08, .74, 1.2 + up, .1, 0x5a2f18, 3, .35), box(.6, .13, .13, .35, 1.45 + up, .16, pal.cloth, 3), box(.4, .13, .13, .2, 1.45 + up, -.2, pal.cloth, 3), cyl(.1, .1, .5, -.28, 1.2 + up, .2, 0x6b3a1e, 0, 6, .4));
  if (kind === 'nu') L.push(box(.85, .1, .1, .5, 1.42, 0, WOOD, 3), box(.08, .07, .62, .84, 1.45, .28, 0x4a3020, 3, 0, .35), box(.08, .07, .62, .84, 1.45, -.28, 0x4a3020, 3, 0, -.35), box(.45, .13, .13, .25, 1.38, .26, pal.cloth, 3, 0, .5), box(.45, .13, .13, .25, 1.38, -.26, pal.cloth, 3, 0, -.5), cyl(.1, .1, .5, -.3, 1.3, .1, WOOD, 0, 6, .4));
  return L;
}
function horse(pal, coat) {
  const mane = 0x1d1512, L = [box(1.45, .58, .5, 0, 1.18, 0, coat), box(.5, .75, .3, .78, 1.55, 0, coat, 0, -.55), box(.55, .26, .24, 1.12, 1.92, 0, coat, 0, -.35), box(.42, .6, .08, .68, 1.75, 0, mane, 0, -.55), box(.12, .7, .14, -.8, 1.1, 0, mane, 0, -.3), box(.65, .1, .58, .02, 1.5, 0, pal.cloth), box(.12, .3, .54, .55, 1.25, 0, pal.trim)];
  for (const z of [-.17, .17]) L.push(box(.16, .95, .15, .52, .47, z, coat, 4), box(.16, .95, .15, -.55, .47, z, coat, 5));
  return L;
}
const shift = (L, x, y, z) => (L.forEach(p => p.geo.translate(x, y, z)), L);
/* 戰車：四馬並駕，車上三人：御者、弩手、持戟 */
function chariot(pal) {
  const L = []; for (const z of [-1.05, -.36, .36, 1.05]) L.push(...shift(horse(pal, z * z > 1 ? 0x4a2c1c : 0x6e4428).filter((_, i) => i !== 5), 2.75, 0, z));
  L.push(box(1.5, .14, 1.7, 0, .95, 0, WOOD), box(.1, .6, 1.7, .72, 1.25, 0, pal.cloth), box(1.4, .5, .1, 0, 1.2, .85, pal.cloth), box(1.4, .5, .1, 0, 1.2, -.85, pal.cloth), box(1.5, .1, .1, 0, 1.5, .86, pal.trim), box(1.5, .1, .1, 0, 1.5, -.86, pal.trim), box(3.2, .1, .12, 2.1, 1, 0, WOOD), box(.12, .1, 2.5, 3, 1.55, 0, pal.trim), cyl(.07, .07, 2.6, 0, .72, 0, BRONZE, 0, 5, 0, Math.PI / 2));
  for (const z of [-1.12, 1.12]) { for (let a = 0; a < 6; a++) L.push(box(.08, 1.3, .06, 0, .72, z, 0x8a5c34, 6, a * Math.PI / 6)); for (let a = 0; a < 12; a++) { const g = new THREE.BoxGeometry(.4, .11, .12).translate(0, .68, 0).rotateZ(a * Math.PI / 6).translate(0, .72, z); L.push({ geo: g, color: 0x3a2418, part: 6 }); } }
  const crew = (k, x, z) => shift(man(k, pal).filter(p => p.part !== 1 && p.part !== 2), x, .55, z); L.push(...crew('lead', .35, 0), ...crew('nu', -.2, -.5), ...crew('ji', -.25, .5)); return merge(L);
}
function soldierGeo(type, state, lead) {
  const pal = PAL[state], kind = { wunu: 'wuzu', jinnu: 'nu' }[type] || type;
  if (type === 'che') return chariot(pal);
  if (type === 'qi' || type === 'beidi' || type === 'qishe') return merge([...horse(pal, lead ? 0xe9e0d0 : { yan: 0xb9a68c, zhao: 0x8a5a30, wei: 0x5b3420, qin: 0x3a2a22 }[state] || 0x74492b), ...man(lead ? 'lead' : kind, pal, .78, true)]);
  const L = man(kind, pal); if (type === 'jinnu') L.push(box(.08, .08, 1.7, .95, 1.5, 0, pal.trim, 3), cyl(.13, .27, .26, 0, 1.96, 0, pal.plate, 0, 7)); if (type === 'wunu') L.push(box(.1, .7, .1, -.38, 1.4, 0, WOOD, 0, .5), box(.08, .08, .8, -.42, 1.6, 0, 0x4a3020)); return merge(L);
}
/* 士兵動作在頂點著色器裡算：走路擺腿、出手前刺 */
function soldierMaterial() {
  const m = new THREE.MeshLambertMaterial({ vertexColors: true });
  m.onBeforeCompile = s => {
    s.vertexShader = s.vertexShader.replace('#include <common>', `#include <common>
      attribute float aPart; attribute vec3 aAnim;
      vec3 turn(vec3 p, float py, float a){ float c=cos(a), s=sin(a); p.y-=py; return vec3(c*p.x-s*p.y, s*p.x+c*p.y+py, p.z); }`)
      .replace('#include <begin_vertex>', `vec3 transformed = position; float sw = sin(aAnim.x)*aAnim.y;
      if(aPart>.5&&aPart<1.5) transformed=turn(transformed,.86,sw); else if(aPart>1.5&&aPart<2.5) transformed=turn(transformed,.86,-sw);
      else if(aPart>2.5&&aPart<3.5){ transformed=turn(transformed,1.4,-aAnim.z*.55); transformed.x+=aAnim.z*.5; }
      else if(aPart>3.5&&aPart<4.5) transformed=turn(transformed,1.,sw*1.2); else if(aPart>5.5) transformed=turn(transformed,.72,-aAnim.x*.7); else if(aPart>4.5) transformed=turn(transformed,1.,-sw*1.2);
      transformed.y += abs(cos(aAnim.x))*aAnim.y*.09;`);
  };
  return m;
}
function pineGeo() { return merge([cyl(.16, .26, 2, 0, 1, 0, 0x4a3328, 0, 5), cyl(0, 1.9, 2.6, 0, 2.7, 0, 0x2f4a42, 0, 7), cyl(0, 1.5, 2.3, .06, 4.1, 0, 0x3a5a4a, 0, 7), cyl(0, 1, 2, 0, 5.5, .05, 0x4a6b52, 0, 7)]); }
function rockGeo() { return merge([{ geo: new THREE.IcosahedronGeometry(1, 0).scale(1.2, .75, 1), color: 0x8b7c80 }]); }
function flagTexture(ch, state) {
  const c = document.createElement('canvas'); c.width = 128; c.height = 192; const k = c.getContext('2d'), p = PAL[state], hex = n => '#' + n.toString(16).padStart(6, '0');
  k.fillStyle = hex(p.cloth); k.fillRect(0, 0, 128, 192); k.strokeStyle = hex(p.trim); k.lineWidth = 9; k.strokeRect(9, 9, 110, 174);
  k.fillStyle = state === 'han' ? '#2a1c14' : '#fff6e0'; k.textAlign = 'center'; k.textBaseline = 'middle'; k.font = '900 88px "Noto Serif TC","Songti TC","Noto Serif CJK TC",serif'; k.fillText(ch, 64, 100);
  return new THREE.CanvasTexture(c);
}
function glowTexture() {
  const c = document.createElement('canvas'); c.width = c.height = 64; const k = c.getContext('2d'), g = k.createRadialGradient(32, 32, 0, 32, 32, 32);
  g.addColorStop(0, 'rgba(255,240,190,1)'); g.addColorStop(.18, 'rgba(255,175,80,.8)'); g.addColorStop(.5, 'rgba(255,110,40,.2)'); g.addColorStop(1, 'rgba(255,80,20,0)'); k.fillStyle = g; k.fillRect(0, 0, 64, 64);
  return new THREE.CanvasTexture(c);
}
