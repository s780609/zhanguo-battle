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
/* 零件編號：頂點著色器依它決定怎麼動。legA/legB 是馬的對角兩組腿 */
const PART = { body: 0, legL: 1, legR: 2, armThrust: 3, legA: 4, legB: 5, wheel: 6, armChop: 7, armSweep: 8, armShoot: 9, armOff: 10, shinL: 11, shinR: 12, neck: 13, shield: 14, shinA: 15, shinB: 16 };
const MODEL_BUDGET = { foot: 700, horse: 1300, che: 4000 };       // 三角形上限
const HIP = .9, KNEE = .48, SHOULDER = 1.42;                       // 關節高度（公尺，放大前）
const SKIN = 0xd3a074, HAIR = 0x1c1514, WOOD = 0x6e4a2c, BRONZE = 0xc9a24e, BLADE = 0xddd3aa, HEMP = 0xa89878, SHOE = 0x1e1a18, FUR = 0xcfc4ae, LEATHER = 0x5a3a24;

/* [{geo, color, part, k, j, kd}] → 單一幾何體。k 是明暗倍率；j 是零件轉動的關節位置，kd 是膝蓋在關節下方多遠。
   朝下的面自動壓暗，沒有陰影時形體也立得起來 */
function merge(list) {
  const P = [], N = [], C = [], A = [], J = [], c = new THREE.Color();
  for (const { geo, color, part = 0, k = 1, j, kd = 0 } of list) {
    const g = geo.index ? geo.toNonIndexed() : geo; g.computeVertexNormals();
    const p = g.attributes.position.array, n = g.attributes.normal.array;
    for (let i = 0; i < p.length; i += 3) {
      c.set(color).multiplyScalar(k * (n[i + 1] < -.6 ? .7 : 1)); P.push(p[i], p[i + 1], p[i + 2]); N.push(n[i], n[i + 1], n[i + 2]); C.push(c.r, c.g, c.b); A.push(part);
      J.push(j ? j[0] : 0, j ? j[1] : 0, j ? j[2] : 0, kd);
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(N, 3));
  g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setAttribute('aPart', new THREE.Float32BufferAttribute(A, 1)); g.setAttribute('aJ', new THREE.Float32BufferAttribute(J, 4));
  return g;
}
const box = (w, h, d, x, y, z, color, part, rz = 0, ry = 0, rx = 0) => ({ geo: new THREE.BoxGeometry(w, h, d).rotateX(rx).rotateZ(rz).rotateY(ry).translate(x, y, z), color, part });
const cyl = (r1, r2, h, x, y, z, color, part, seg = 6, rz = 0, rx = 0, sx = 1, open = false) => ({ geo: new THREE.CylinderGeometry(r1, r2, h, seg, 1, open).scale(sx, 1, 1).rotateZ(rz).rotateX(rx).translate(x, y, z), color, part });
const ball = (r, x, y, z, color, part, sy = 1, sx = 1) => ({ geo: new THREE.IcosahedronGeometry(r, 0).scale(sx, sy, 1).translate(x, y, z), color, part });
const _q = new THREE.Quaternion(), _down = new THREE.Vector3(0, -1, 0), _d = new THREE.Vector3(), _m = new THREE.Matrix4();
/* 從 a 到 b 的一段圓管，a 端半徑 r1、b 端 r2；手腳和桿子都用它 */
const rod = (a, b, r1, r2, color, part, n = 5) => { _d.set(b[0] - a[0], b[1] - a[1], b[2] - a[2]); const len = _d.length(); _q.setFromUnitVectors(_down, _d.normalize()); return { geo: new THREE.CylinderGeometry(r1, r2, len, n, 1, true).applyMatrix4(_m.makeRotationFromQuaternion(_q)).translate((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2), color, part }; };
const lit = (o, k) => (o.k = k, o);

/* 各兵種的裝備。arm 決定出手的動作：thrust 前刺、chop 劈砍、sweep 橫掃、shoot 射擊 */
const KIT = {
  ji: { armor: 'light', weapon: 'ji', arm: 'thrust' }, nu: { armor: 'none', weapon: 'nu', arm: 'shoot', quiver: 1 },
  jiji: { armor: 'light', weapon: 'jian', arm: 'chop', shield: 'round' }, wuzu: { armor: 'heavy', weapon: 'ji', arm: 'thrust', shield: 'tall' },
  wunu: { armor: 'heavy', weapon: 'ji', arm: 'thrust', shield: 'tall', back: 1 }, ruishi: { armor: 'light', weapon: 'long', arm: 'sweep', bare: 1 },
  xijia: { armor: 'hide', weapon: 'jian', arm: 'chop', shield: 'big' }, jinnu: { armor: 'light', weapon: 'bignu', arm: 'shoot', quiver: 1 },
  qi: { armor: 'light', weapon: 'ji', arm: 'thrust' }, beidi: { armor: 'light', weapon: 'ji', arm: 'thrust', fur: 1 }, qishe: { armor: 'none', weapon: 'bow', arm: 'shoot', quiver: 1 },
  lead: { armor: 'heavy', weapon: 'jian', arm: 'chop', cloak: 1 }, driver: { armor: 'light', weapon: 'reins', arm: 'none' },
};
function halberd(x, z, y0, y1, part) {           // 戟：長桿、矛頭、橫出的戈刃、紅纓
  return [rod([x, y1, z], [x, y0, z], .028, .028, WOOD, part), cyl(0, .05, .36, x, y1 + .18, z, BLADE, part, 4), box(.34, .08, .04, x + .2, y1 - .1, z, BLADE, part, .15), box(.07, .22, .04, x + .05, y1 - .22, z, BLADE, part),
    box(.12, .06, .04, x - .08, y1 - .1, z, BLADE, part), cyl(.055, 0, .24, x, y1 - .44, z, 0xb02a1c, part, 5), cyl(.03, 0, .1, x, y0 + .05, z, BRONZE, part, 4)];
}
function sword(h, ang, len, part) {              // 從手的位置 h 朝前上方 ang 弧度伸出去
  const dx = Math.sin(ang), dy = Math.cos(ang), at = t => [h[0] + dx * t, h[1] + dy * t, h[2]];
  return [box(.05, .2, .05, ...at(0), 0x3a241c, part, -ang), box(.05, .04, .17, ...at(.11), BRONZE, part, -ang), box(.035, len, .075, ...at(.13 + len / 2), BLADE, part, -ang)];
}
function crossbow(part, big) {                   // 平端在胸前；大弩的弓臂較寬，前端有腳踏環
  const w = big ? .72 : .5, L = [box(.8, .07, .07, .54, 1.37, .02, WOOD, part), box(.02, .02, w * 1.7, .74, 1.39, .02, 0xe8e0c8, part)];
  for (const s of [-1, 1]) L.push(box(.07, .05, w, .88, 1.39, .02 + s * w * .47, big ? 0x2f2420 : 0x4a3020, part, 0, s * .32));
  if (big) L.push(box(.03, .16, .13, .96, 1.37, .02, BRONZE, part)); return L;
}
function headgear(state, y, lead) {
  const p = PAL[state], back = box(.09, .13, .22, -.09, 1.69 + y, 0, HAIR);
  if (lead) return [box(.2, .08, .23, -.03, 1.81 + y, 0, HAIR), back, box(.11, .15, .12, -.02, 1.91 + y, 0, BRONZE), box(.03, .03, .3, -.02, 1.9 + y, 0, 0xf2ead8), box(.03, .16, .1, .045, 1.93 + y, 0, p.trim)];
  switch (state) {
    case 'qin': return [box(.2, .08, .23, -.03, 1.81 + y, 0, HAIR), back, ball(.07, -.03, 1.9 + y, .07, HAIR), cyl(.072, .072, .025, -.03, 1.86 + y, .07, p.trim, 0, 6)];           // 偏右的髮髻
    case 'chu': return [cyl(.09, .15, .13, 0, 1.81 + y, 0, LEATHER, 0, 7), cyl(.155, .16, .035, 0, 1.745 + y, 0, p.trim, 0, 7, 0, 0, 1, true), back, cyl(0, .04, .46, -.09, 2.08 + y, 0, 0xf2ead8, 0, 4, -.3)];   // 皮冑、高羽
    case 'qi': return [ball(.155, 0, 1.77 + y, 0, 0xa88a48, 0, .82), box(.06, .17, .27, -.13, 1.66 + y, 0, p.plate), cyl(.02, .03, .06, 0, 1.92 + y, 0, p.trim, 0, 5)];                 // 圓頂冑、護頸
    case 'yan': return [cyl(.13, .17, .15, 0, 1.81 + y, 0, FUR, 0, 7), box(.1, .15, .05, -.02, 1.69 + y, .135, FUR), box(.1, .15, .05, -.02, 1.69 + y, -.135, FUR), back];              // 毛皮帽
    case 'zhao': return [cyl(0, .15, .3, -.02, 1.92 + y, 0, 0x4a2f1c, 0, 6, .12), cyl(.155, .16, .05, 0, 1.76 + y, 0, p.trim, 0, 6), back];                                             // 胡服尖帽
    case 'wei': return [cyl(.075, .14, .12, 0, 1.81 + y, 0, BRONZE, 0, 7), cyl(.145, .15, .035, 0, 1.745 + y, 0, p.trim, 0, 7, 0, 0, 1, true), box(.06, .16, .25, -.12, 1.67 + y, 0, BRONZE), cyl(0, .05, .28, -.09, 1.98 + y, 0, 0xb02a1c, 0, 5, -.9)];   // 銅冑、馬鬃纓
    default: return [cyl(.14, .125, .13, 0, 1.82 + y, 0, LEATHER, 0, 7), cyl(.13, .13, .035, 0, 1.76 + y, 0, p.trim, 0, 7, 0, 0, 1, true), back];                                       // 韓：平頂皮弁
  }
}
/* 人形。opts = { kind, pal, state, up, seated, lead }；正面朝 +x，持械手在 +z。
   up 是整個人抬高多少（騎馬、站車上）；seated 是跨坐，腿不動 */
function man({ kind, pal, state, up = 0, seated = false, lead = false, still = false }) {
  const K = KIT[lead ? 'lead' : kind], P = PART, y = up, L = [], A = K.armor, plate = A === 'hide' ? 0x77714a : pal.plate, torso = A === 'none' ? pal.cloth : plate;
  for (const s of [-1, 1]) {                                                    // 腿：大腿、小腿、鞋
    const th = s < 0 ? P.legL : P.legR, sh = s < 0 ? P.shinL : P.shinR;
    if (seated) { const k = [.3, .64 + y, s * .31], f = [.26, .2 + y, s * .34]; L.push(rod([0, HIP + y, s * .15], k, .095, .075, pal.dark, 0), rod(k, f, .068, .052, HEMP, 0), box(.24, .08, .11, f[0] + .06, f[1], f[2], SHOE, 0)); }
    else { const z = s * .105; L.push(rod([0, HIP + y, z], [0, KNEE + y, z], .095, .074, pal.dark, th), rod([0, KNEE + y, z], [0, .07 + y, z], .07, .052, HEMP, sh), box(.25, .08, .11, .05, .04 + y, z, SHOE, sh)); }
  }
  if (!seated) L.push(cyl(.2, .285, .44, 0, .82 + y, 0, pal.cloth, 0, 7, 0, 0, .8), lit(cyl(.285, .29, .035, 0, .615 + y, 0, pal.dark, 0, 7, 0, 0, .8, true), 1.2));   // 深衣下襬
  else L.push(cyl(.2, .25, .2, 0, .95 + y, 0, pal.cloth, 0, 7, 0, 0, .8));
  if (A === 'heavy') L.push(cyl(.215, .265, .15, 0, .96 + y, 0, plate, 0, 7, 0, 0, .82, true), lit(cyl(.245, .3, .15, 0, .83 + y, 0, plate, 0, 7, 0, 0, .82, true), 1.35), cyl(.3, .305, .03, 0, .752 + y, 0, pal.trim, 0, 7, 0, 0, .82, true));
  else if (A !== 'none') L.push(lit(cyl(.21, .26, .17, 0, .95 + y, 0, plate, 0, 7, 0, 0, .82, true), 1.3));
  L.push(cyl(.215, .185, .2, 0, 1.36 + y, 0, torso, 0, 7, 0, 0, .74), lit(cyl(.19, .178, .13, 0, 1.2 + y, 0, torso, 0, 7, 0, 0, .74, true), A === 'none' ? .86 : 1.35), cyl(.178, .175, .1, 0, 1.09 + y, 0, torso, 0, 7, 0, 0, .74, true));   // 胸：三段深淺色帶
  L.push(cyl(.185, .185, .055, 0, 1.035 + y, 0, pal.trim, 0, 7, 0, 0, .76, true), box(.05, .06, .07, .15, 1.035 + y, 0, BRONZE));                                  // 腰帶、帶鉤
  L.push(cyl(.09, .2, .07, 0, 1.49 + y, 0, K.bare ? SKIN : pal.cloth, 0, 6, 0, 0, .74, true), cyl(.062, .07, .1, 0, 1.56 + y, 0, SKIN, 0, 5, 0, 0, 1, true));
  L.push(ball(.125, .01, 1.7 + y, 0, SKIN, 0, 1.12, .95), box(.03, .05, .07, .1, 1.6 + y, 0, 0x33241c), ...headgear(state, y, lead));     // 鬍鬚只用一小塊色塊暗示
  if (K.fur) L.push(box(.1, .2, .5, -.13, 1.4 + y, 0, FUR), box(.3, .07, .2, 0, 1.47 + y, .22, FUR), box(.3, .07, .2, 0, 1.47 + y, -.22, FUR));                     // 毛皮披肩
  if (K.cloak) L.push(seated ? box(.05, .66, .56, -.33, 1.2 + y, 0, pal.cloth, 0, -.5) : box(.05, .95, .56, -.2, 1 + y, 0, pal.cloth, 0, -.13), seated ? box(.055, .06, .58, -.485, .92 + y, 0, pal.trim, 0, -.5) : box(.055, .06, .58, -.265, .54 + y, 0, pal.trim, 0, -.13));   // 披風
  const armPart = { thrust: P.armThrust, chop: P.armChop, sweep: P.armSweep, shoot: P.armShoot, none: 0 }[K.arm], two = K.arm === 'sweep' || K.arm === 'shoot';
  const arm = (s, el, hd, part, bare) => { const sh = [0, SHOULDER + y, s * .27], e = [el[0], el[1] + y, el[2]], h = [hd[0], hd[1] + y, hd[2]]; L.push(rod(sh, e, .066, .054, bare ? SKIN : pal.cloth, part), rod(e, h, .052, .044, bare ? SKIN : A === 'none' ? pal.cloth : LEATHER, part), box(.085, .085, .085, h[0] + .02, h[1], h[2], SKIN, part)); };
  for (const s of [-1, 1]) {                                                    // 披膊
    if (A === 'none' || (K.bare && s > 0)) continue;
    L.push(lit(box(A === 'hide' ? .26 : .2, .09, .17, 0, 1.455 + y, s * .255, plate, 0, 0, 0, s * .35), 1.3)); if (A === 'heavy') L.push(box(.19, .13, .05, 0, 1.36 + y, s * .33, plate, 0, 0, 0, s * .12), box(.2, .03, .055, 0, 1.29 + y, s * .34, pal.trim, 0, 0, 0, s * .12));
  }
  const W = K.weapon, off = seated || still ? 0 : P.armOff;
  if (W === 'ji') { arm(1, [.06, 1.15, .3], [.27, 1.08, .32], armPart); L.push(...halberd(.3, .34, seated ? .25 + y : 0, (seated ? 2.75 : kind === 'ji' ? 3.2 : 2.95) + y, armPart)); }
  else if (W === 'jian') { arm(1, [.02, 1.14, .31], [.26, 1.06, .33], armPart); L.push(...sword([.29, 1.08 + y, .33], .5, lead ? .9 : .78, armPart)); }
  else if (W === 'long') { arm(1, [.1, 1.2, .3], [.3, 1.14, .07], armPart, true); arm(-1, [.1, 1.2, -.3], [.29, 1.1, -.05], armPart); L.push(...sword([.31, 1.12 + y, .01], .44, 1.2, armPart)); }
  else if (W === 'nu' || W === 'bignu') { arm(1, [.05, 1.2, .3], [.3, 1.31, .1], armPart); arm(-1, [.2, 1.17, -.28], [.56, 1.29, -.05], armPart); L.push(...crossbow(armPart, W === 'bignu').map(o => (o.geo.translate(0, y, 0), o))); }
  else if (W === 'bow') { arm(-1, [.3, 1.36, -.26], [.58, 1.42, -.12], armPart); arm(1, [.02, 1.3, .3], [.24, 1.42, .08], armPart); for (const s of [-1, 1]) L.push(box(.04, .56, .05, .57, 1.42 + y + s * .26, -.12, 0x5a2f18, armPart, s * .28)); L.push(box(.015, 1.04, .015, .5, 1.42 + y, -.12, 0xe8e0c8, armPart)); }
  else { arm(1, [.1, 1.2, .28], [.36, 1.2, .12], 0); arm(-1, [.1, 1.2, -.28], [.36, 1.2, -.12], 0); }                 // 御者：雙手握韁
  if (!two && W !== 'reins') {                                                                   // 另一隻手：持盾、握韁，或空著
    if (K.shield) {
      arm(-1, [.02, 1.15, -.3], [.24, 1.1, -.3], P.shield); const x = .34, z = -.3, c = 1.08 + y, S = P.shield;
      if (K.shield === 'tall') { for (const [dz, ry, k] of [[-.16, .32, .8], [0, 0, 1], [.16, -.32, .8]]) L.push(lit(box(.05, .98, .18, x - Math.abs(dz) * .28, c, z + dz, pal.plate, S, 0, ry), k)); L.push(box(.06, .08, .5, x - .03, c + .505, z, pal.cloth, S), box(.06, .08, .5, x - .03, c - .505, z, pal.cloth, S), box(.07, .96, .05, x + .012, c, z, pal.cloth, S), ball(.07, x + .04, c + .02, z, BRONZE, S, 1, .5)); }
      else if (K.shield === 'round') L.push(cyl(.37, .37, .04, x, c + .06, z, pal.dark, S, 8, Math.PI / 2), cyl(.3, .3, .05, x + .01, c + .06, z, pal.cloth, S, 8, Math.PI / 2), cyl(.09, .12, .07, x + .05, c + .06, z, BRONZE, S, 6, Math.PI / 2));
      else L.push(box(.06, 1.08, .72, x, c - .02, z, 0x8a8558, S), box(.065, .09, .74, x + .005, c + .5, z, pal.dark, S), box(.065, .09, .74, x + .005, c - .54, z, pal.dark, S), box(.07, .9, .07, x + .01, c - .02, z - .2, pal.cloth, S), box(.07, .9, .07, x + .01, c - .02, z + .2, pal.cloth, S), ball(.09, x + .04, c, z, BRONZE, S, 1, .5));
    } else if (seated) arm(-1, [.05, 1.15, -.28], [.3, 1.12, -.12], 0);
    else arm(-1, [-.02, 1.14, -.3], [.13, .93, -.31], off);
  }
  if (K.quiver) L.push(box(.1, .42, .13, -.17, 1.02 + y, .2, LEATHER, 0, -.25), box(.07, .1, .1, -.22, 1.27 + y, .2, 0xe8e0c8, 0, -.25));
  if (K.back) L.push(box(.06, .62, .06, -.2, 1.25 + y, 0, WOOD, 0, .3), box(.05, .05, .7, -.22, 1.45 + y, 0, 0x4a3020));                                           // 背上的弩
  for (const o of L) {                                                          // 每個零件繞哪個關節轉
    const p = o.part || 0; if (!p) continue;
    if (p === P.legL || p === P.shinL) o.j = [0, HIP + y, -.105]; else if (p === P.legR || p === P.shinR) o.j = [0, HIP + y, .105];
    else o.j = [0, SHOULDER + y, two ? 0 : p === P.armOff || p === P.shield ? -.27 : .27]; if (p === P.shinL || p === P.shinR) o.kd = HIP - KNEE;
  }
  return L;
}
/* 馬：正面朝 +x。對角的兩條腿同一組（A：左前右後，B：右前左後），腿分上下兩段，跑起來會彎 */
function horse(pal, coat, saddle = true) {
  const P = PART, mane = 0x1d1512, L = [cyl(.27, .29, 1.25, 0, 1.2, 0, coat, 0, 7, Math.PI / 2, 0, 1.12), ball(.33, .55, 1.23, 0, coat, 0, 1.02, .9), ball(.34, -.56, 1.25, 0, coat, 0, 1, .95), rod([-.7, 1.4, 0], [-.92, .72, 0], .07, .03, mane, 0)];
  const neck = [rod([.6, 1.3, 0], [1.02, 1.98, 0], .22, .13, coat, P.neck, 6), box(.5, .2, .2, 1.2, 1.9, 0, coat, P.neck, -.62), lit(box(.18, .15, .16, 1.42, 1.72, 0, coat, P.neck, -.62), .8), box(.52, .12, .05, .74, 1.74, 0, mane, P.neck, 1.02), cyl(0, .04, .11, 1.02, 2.08, .07, coat, P.neck, 3), cyl(0, .04, .11, 1.02, 2.08, -.07, coat, P.neck, 3)];
  neck.forEach(o => o.j = [.62, 1.35, 0]); L.push(...neck);
  for (const [x, z, a] of [[.5, -.16, 1], [-.55, .16, 1], [.5, .16, 0], [-.55, -.16, 0]]) {
    const up = a ? P.legA : P.legB, lo = a ? P.shinA : P.shinB, j = [x, 1.05, z], hind = x < 0;
    L.push({ ...rod([x, 1.08, z], [x, .55, z], hind ? .125 : .105, .062, coat, up), j }, { ...lit(rod([x, .55, z], [x, .08, z], .052, .042, coat, lo), .72), j, kd: .5 }, { ...box(.12, .09, .11, x + .02, .045, z, 0x1a1412, lo), j, kd: .5 });
  }
  if (saddle) { L.push(box(.62, .06, .64, 0, 1.53, 0, pal.cloth), box(.64, .035, .66, 0, 1.5, 0, pal.trim)); for (const z of [-.31, .31]) L.push(box(.5, .3, .03, 0, 1.36, z, pal.cloth), box(.52, .045, .035, 0, 1.2, z, pal.trim)); }
  return L;
}
const LEGS = new Set([PART.legL, PART.legR, PART.shinL, PART.shinR]);
const shift = (L, x, y, z) => (L.forEach(p => { p.geo.translate(x, y, z); if (p.j) p.j = [p.j[0] + x, p.j[1] + y, p.j[2] + z]; }), L);
/* 戰車：四馬並駕，輻條車輪，車上有傘蓋和三人（御者、弩手、戟手） */
function chariot(pal, state) {
  const L = [], FLOOR = 1.02; for (const z of [-1.05, -.36, .36, 1.05]) L.push(...shift(horse(pal, z * z > 1 ? 0x4a2c1c : 0x6e4428, false), 2.75, 0, z));
  L.push(box(1.5, .14, 1.7, 0, .95, 0, WOOD), box(.1, .55, 1.7, .72, 1.27, 0, pal.cloth), box(1.4, .45, .08, 0, 1.22, .85, pal.cloth), box(1.4, .45, .08, 0, 1.22, -.85, pal.cloth), box(1.5, .08, .1, 0, 1.48, .86, pal.trim), box(1.5, .08, .1, 0, 1.48, -.86, pal.trim), box(.12, .08, 1.8, .73, 1.57, 0, pal.trim));
  L.push(rod([.7, .95, 0], [3.5, 1.5, 0], .06, .05, WOOD, 0), box(.1, .09, 2.6, 3.38, 1.6, 0, pal.trim), cyl(.06, .06, 2.5, 0, .72, 0, BRONZE, 0, 5, 0, Math.PI / 2), box(2.75, .015, .015, 2.05, 2, .1, 0x2a1c14, 0, -.13), box(2.75, .015, .015, 2.05, 2, -.1, 0x2a1c14, 0, -.13));
  L.push(rod([-.5, FLOOR, 0], [-.5, 3.25, 0], .03, .03, WOOD, 0), cyl(0, .95, .3, -.5, 3.3, 0, pal.cloth, 0, 8), cyl(.95, .97, .05, -.5, 3.13, 0, pal.trim, 0, 8, 0, 0, 1, true));          // 傘蓋
  for (const z of [-1.12, 1.12]) {                                               // 車輪：輪圈、八根輻條、轂
    const j = [0, .72, z], rim = { geo: new THREE.TorusGeometry(.67, .05, 4, 12).translate(0, .72, z), color: 0x3a2418, part: PART.wheel, j }; L.push(rim, { ...cyl(.1, .1, .16, 0, .72, z, BRONZE, PART.wheel, 6, 0, Math.PI / 2), j });
    for (let a = 0; a < 4; a++) L.push({ ...box(.06, 1.3, .05, 0, .72, z, 0x8a5c34, PART.wheel, a * Math.PI / 4), j });
  }
  const crew = (kind, x, z) => shift(man({ kind, pal, state, still: true }).map(p => (LEGS.has(p.part) ? { ...p, part: 0, j: null, kd: 0 } : p)), x, FLOOR, z);
  L.push(...crew('driver', .32, 0), ...crew('nu', -.15, -.5), ...crew('ji', -.2, .5)); return merge(L);
}
function soldierGeo(type, state, lead) {
  const pal = PAL[state];
  if (type === 'che') return chariot(pal, state);
  if (type === 'qi' || type === 'beidi' || type === 'qishe') return merge([...horse(pal, lead ? 0xe9e0d0 : { yan: 0xb9a68c, zhao: 0x8a5a30, wei: 0x5b3420, qin: 0x3a2a22 }[state] || 0x74492b), ...man({ kind: type, pal, state, up: .65, seated: true, lead })]);
  return merge(man({ kind: type, pal, state }));
}
/* 士兵動作全在頂點著色器裡算，每個零件繞自己的關節（aJ）轉。
   aAnim = (步伐相位, 移動量 0–0.62；騎乘與戰車給負值, 出手進度 1→0, 戒備 0–1) */
const ANIM_TIME = { value: 0 };                // 每幀由 game.js 更新，待機呼吸用
const animChunk = [`#include <common>
  attribute float aPart; attribute vec4 aAnim; attribute vec4 aJ; uniform float uTime;
  vec3 pit(vec3 p, vec2 c, float a){ float k=cos(a), s=sin(a); p.xy-=c; return vec3(k*p.x-s*p.y+c.x, s*p.x+k*p.y+c.y, p.z); }
  vec3 yaw(vec3 p, vec2 c, float a){ float k=cos(a), s=sin(a); p.x-=c.x; p.z-=c.y; return vec3(k*p.x+s*p.z+c.x, p.y, -s*p.x+k*p.z+c.y); }
  float bump(float a, float b, float c, float d, float t){ return smoothstep(a,b,t)*(1.-smoothstep(c,d,t)); }`,
`vec3 transformed = position;
  {
    float ph=aAnim.x, mv=abs(aAnim.y), rider=step(aAnim.y,-.0001), gd=aAnim.w, t=1.-aAnim.z, hit=step(.001,aAnim.z);
    float wind=hit*bump(0.,.2,.26,.46,t), strike=hit*bump(.26,.46,.62,1.,t);      // 蓄力，然後出手
    float sw=sin(ph)*mv*.75, kn=cos(ph)*mv*1.5, br=sin(uTime*1.7+ph*2.3)*(1.-min(1.,mv*4.));
    vec2 J=aJ.xy, K=aJ.xy-vec2(0.,aJ.w); int P=int(aPart+.5);
    if(P==1) transformed=pit(transformed,J,sw);                                   // 大腿
    else if(P==2) transformed=pit(transformed,J,-sw);
    else if(P==11){ transformed=pit(transformed,K,-max(0.,kn)); transformed=pit(transformed,J,sw); }      // 小腿：往前擺時彎膝
    else if(P==12){ transformed=pit(transformed,K,-max(0.,-kn)); transformed=pit(transformed,J,-sw); }
    else if(P==3){ transformed=pit(transformed,J,-gd*1.15-strike*.22-sw*.12*(1.-gd)); transformed.x+=strike*.7-wind*.22; }   // 長兵：放平、前刺
    else if(P==7){ transformed=pit(transformed,J,gd*.45+wind*1.2-strike-sw*.5*(1.-gd)); transformed.x+=strike*.22; }       // 劍：舉起、劈下
    else if(P==8){ transformed=pit(transformed,J,mix(.45,-.15,gd)+wind*.45-strike*.85); transformed=yaw(transformed,vec2(J.x,aJ.z),strike*1.25-wind); }   // 雙手長劍：橫掃
    else if(P==9){ float k=hit*bump(0.,.08,.15,.6,t); transformed=pit(transformed,J,-.55*(1.-gd)+k*.16); transformed.x-=k*.1; transformed.y+=gd*.06; }   // 弩、弓：平端、放箭後座
    else if(P==10) transformed=pit(transformed,J,-sw*1.1+gd*.85);                 // 空著的手：反向擺，戒備時前伸
    else if(P==14){ transformed.y+=gd*.13+abs(sw)*.04; transformed.x+=gd*.07; transformed.z+=gd*.1; }     // 盾：戒備時舉高護身
    else if(P==13) transformed=pit(transformed,J,sin(ph*2.)*mv*.1);               // 馬頸點頭
    else if(P==4) transformed=pit(transformed,J,sw*1.6);                          // 馬腿：對角兩組交錯
    else if(P==5) transformed=pit(transformed,J,-sw*1.6);
    else if(P==15){ transformed=pit(transformed,K,-max(0.,kn)*.9); transformed=pit(transformed,J,sw*1.6); }
    else if(P==16){ transformed=pit(transformed,K,-max(0.,-kn)*.9); transformed=pit(transformed,J,-sw*1.6); }
    else if(P==6) transformed=pit(transformed,J,-ph*.7);                          // 車輪
    if(rider>.5) transformed.y+=abs(cos(ph))*mv*.09;
    else { transformed.y-=(1.-cos(sw))*.9; if(P!=1&&P!=2&&P!=11&&P!=12) transformed.y+=br*.006; }          // 步幅大時身體下沉，後腳才踩得到地
  }`];
const animate = m => { m.onBeforeCompile = s => { s.uniforms.uTime = ANIM_TIME; s.vertexShader = s.vertexShader.replace('#include <common>', animChunk[0]).replace('#include <begin_vertex>', animChunk[1]); }; return m; };
function soldierMaterial() { return animate(new THREE.MeshLambertMaterial({ vertexColors: true })); }
/* 陰影貼圖用：套同一段動作，影子才會跟著揮砍和走路 */
function soldierDepthMaterial() { return animate(new THREE.MeshDepthMaterial({ depthPacking: THREE.RGBADepthPacking })); }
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
