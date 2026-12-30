/* 戰鬥模擬核心：不碰畫面。
   輸入 createBattle(scenario)，每 1/30 秒呼叫 step(w)，結束後用 battleResult(w) 取回倖存者。
   單位是公尺。x 向東，z 向南，朝向 a 的方向是 (cos a, sin a)。 */
const DT = 1 / 30, CELL = 5;
/* 節奏旋鈕：想更快或更慢，改這裡 */
/* 士氣 = 100 − 折損比例 × loss − min(壓力, cap)，低於 routAt 並撐不過 routHold 秒就潰逃。
   壓力最大時約折損六成才會潰；完全沒壓力要折損九成。主將還在的將軍隊，折損與壓力都只算 guard 成，親衛用 GUARD 那組數值。 */
const PACE = { melee: .2, swing: 2.3, bolt: .5, reload: 8.5, move: .78, calm: .09, loss: 95, cap: 28, routAt: 14, routHold: 5, waver: 42, rallyDist: 30, rallyWait: 7, guard: .6 };
const hyp = (a, b) => Math.sqrt(a * a + b * b);      // 比 Math.hypot 快，這裡的數字不會溢位
const clamp = (v, a, b) => v < a ? a : v > b ? b : v;
const smooth = (a, b, v) => { const t = clamp((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
const angDiff = d => Math.atan2(Math.sin(d), Math.cos(d));
const gauss = () => (Math.random() + Math.random() + Math.random() + Math.random() - 2) * 1.2;

/* 兵種。arm 是兵器類別：pole 槍矛、blade 刀劍、bow 弓弩；騎兵和戰車看 cav。
   相剋（COUNTER）：騎馬剋持刀步兵和弓弩兵；槍矛步兵剋騎馬，正面還架得住衝鋒，觸及長；持刀步兵剋槍矛步兵，觸及短。 */
const TYPES = {
  ji:   { name: '戟兵', arm: 'pole', hp: 100, atk: 33, def: 38, armor: .15, dmg: 34, reach: 2.7, speed: 3.5, gap: 2, body: .75 },
  dao:  { name: '刀兵', arm: 'blade', hp: 100, atk: 38, def: 34, armor: .12, dmg: 36, reach: 1.9, speed: 3.8, gap: 2, body: .75 },
  dun:  { name: '盾兵', arm: 'blade', hp: 110, atk: 28, def: 46, armor: .22, dmg: 28, reach: 1.8, speed: 3.3, gap: 2, body: .78, block: .5, steady: .85 },
  nu:   { name: '弩兵', arm: 'bow', hp: 85, atk: 16, def: 16, armor: .05, dmg: 24, reach: 1.9, speed: 3.5, gap: 2.1, body: .75, range: 78, ammo: 18, bolt: 74 },
  jiji: { name: '技擊', arm: 'blade', hp: 126, atk: 49, def: 40, armor: .22, dmg: 38, reach: 2, speed: 4.4, gap: 2, body: .75, block: .15, fickle: true },
  /* 七國特色兵 */
  wuzu:   { name: '武卒', arm: 'pole', hp: 125, atk: 38, def: 43, armor: .38, dmg: 38, reach: 2.6, speed: 3.5, gap: 2, body: .78, block: .4, steady: .7 },
  ruishi: { name: '銳士', arm: 'blade', hp: 122, atk: 45, def: 36, armor: .17, dmg: 42, reach: 2.1, speed: 4.2, gap: 2.1, body: .75, steady: .8 },
  xijia:  { name: '犀甲', arm: 'blade', hp: 122, atk: 35, def: 45, armor: .32, dmg: 34, reach: 2, speed: 3.2, gap: 2, body: .78, block: .3 },
  jinnu:  { name: '勁弩', arm: 'bow', hp: 85, atk: 15, def: 15, armor: .08, dmg: 23, reach: 1.9, speed: 3.4, gap: 2.1, body: .75, range: 100, ammo: 11, bolt: 61, sharp: .85 },
  beidi:  { name: '北騎', hp: 155, atk: 40, def: 30, armor: .12, dmg: 45, reach: 2.7, speed: 8.8, gap: 3.2, body: 1.15, cav: true, charge: 2.9, steady: .6 },
  qishe:  { name: '騎射', hp: 135, atk: 29, def: 26, armor: .06, dmg: 34, reach: 2.4, speed: 9.2, gap: 3.4, body: 1.15, cav: true, charge: 2, range: 48, ammo: 22, bolt: 66, kite: true },
  che:    { name: '戰車', hp: 640, atk: 42, def: 34, armor: .25, dmg: 70, reach: 4.2, speed: 7.4, gap: 7.4, body: 2.4, cav: true, charge: 2.4, sweep: 3, big: true },
  qi:   { name: '騎兵', hp: 150, atk: 37, def: 28, armor: .12, dmg: 42, reach: 2.7, speed: 8.5, gap: 3.2, body: 1.15, cav: true, charge: 2 },
};
/* 每個兵種補齊同一組欄位、同一個順序：物件形狀一致，模擬迴圈裡讀取才快 */
{ const keys = [...new Set(Object.values(TYPES).flatMap(Object.keys))]; for (const t in TYPES) TYPES[t] = Object.fromEntries(keys.map(k => [k, TYPES[t][k]])); }
const GUARD = { ...TYPES.qi, name: '親衛', hp: 230, atk: 42, def: 44, armor: .34, dmg: 44, steady: .7 };      // 將軍隊：騎兵的樣子，但生命、防、甲都高
const COUNTER = { cavBlade: 2, cavBow: 2, poleCav: 1.8, bladePole: 1.35, brace: .3 };
const edge = (A, D) => A.cav ? (D.arm === 'blade' ? COUNTER.cavBlade : D.arm === 'bow' ? COUNTER.cavBow : 1) : A.arm === 'pole' && D.cav ? COUNTER.poleCav : A.arm === 'blade' && D.arm === 'pole' ? COUNTER.bladePole : 1;
/* 衝鋒的傷害倍率。槍矛步兵正面迎著衝鋒（dir 0）只吃到 brace 成的加成；側面和背後照樣吃滿 */
const chargeOf = (A, D, dir) => { const c = A.charge || 2; return D.arm === 'pole' && dir === 0 ? 1 + (c - 1) * COUNTER.brace : c; };

/* 地形：一條彎曲山谷，兩側是山 */
const wave = (x, z) => Math.sin(x * .07 + z * .05) + Math.sin(x * .13 - z * .09 + 2) * .6 + Math.sin(z * .21 + x * .03) * .3;
const river = x => 7 * Math.sin(x / 34), FORDS = [-44, 44], fordAt = x => Math.max(...FORDS.map(f => 1 - smooth(13, 18, Math.abs(x - f))));
/* 自由會戰的戰場大小（從中心到邊界）。界內大致平坦，出了邊界才隆起成山坡 */
const FIELD = { x: 130, z: 150 }, rim = (x, z) => smooth(4, 62, hyp(Math.max(0, Math.abs(x) - FIELD.x), Math.max(0, Math.abs(z) - FIELD.z)));
/* 樹林：每片是一個橢圓 [x, z, 半寬, 半深]，都在界內、走得進去，兩軍各半對稱。wood() 在林中是 1，林緣漸減到 0。馬陵沒有。
   林中（GROVE）：步兵和車騎的速度乘上 foot、cav；衝鋒加成只剩 charge 成，也不再必中；落進林中的箭有 cover 的機會被樹擋掉 */
const WOODS = {
  plain: [[-106, 12, 19, 58], [106, -12, 19, 58], [-24, 21, 15, 12], [24, -21, 15, 12]],
  pass: [[-102, 92, 20, 40], [102, -92, 20, 40], [102, 92, 20, 40], [-102, -92, 20, 40], [-84, 0, 36, 20], [84, 0, 36, 20]],
  river: [[-106, 72, 19, 48], [106, -72, 19, 48], [106, 72, 19, 48], [-106, -72, 19, 48], [2, 30, 13, 9], [-2, -30, 13, 9]],
};
const GROVE = { foot: .85, cav: .5, charge: .35, cover: .45 };
const wood = (x, z) => { let k = 0; for (const [a, b, rx, rz] of MAP.woods || []) { const d = hyp((x - a) / rx, (z - b) / rz); if (d < 1.06) k = Math.max(k, 1 - smooth(.9, 1.06, d)); } return k; };
const woodSpeed = (T, x, z) => 1 - (1 - (T.cav ? GROVE.cav : GROVE.foot)) * wood(x, z), woodCharge = (c, k) => 1 + (c - 1) * (1 - (1 - GROVE.charge) * k);
const MAPS = {
  maling: { road: z => 8 * Math.sin(z / 36) + 3 * Math.sin(z / 17 + 1), height: valley },
  plain: { woods: WOODS.plain, road: () => 0, height: (x, z) => wave(x * .6, z * .6) * .8 + 5.5 * Math.exp(-((x + 60) ** 2 + (z + 6) ** 2) / 700) + 5.5 * Math.exp(-((x - 60) ** 2 + (z - 6) ** 2) / 700) + rim(x, z) * (16 + wave(x, z) * 4) },
  pass: { woods: WOODS.pass, road: () => 0, height: (x, z) => { const k = Math.exp(-((z / 34) ** 2)), d = Math.abs(x - 5 * Math.sin(z / 20)); return wave(x, z) * .25 + k * smooth(15, 34, d) * (13 + wave(x, z) * 1.3) + rim(x, z) * 20; } },
  river: { woods: WOODS.river, road: () => 0,
    height: (x, z) => { const k = 1 - smooth(6, 13, Math.abs(z - river(x))); return (wave(x * .7, z * .7) * .4 + .5) * (1 - k) - k * (2 - 1.2 * fordAt(x)) + rim(x, z) * (14 + wave(x, z) * 4); },
    deep: (x, z) => Math.abs(z - river(x)) < 9 ? 1 - fordAt(x) : 0,
    /* 目標在對岸時，先繞到最近的淺灘 */
    route(x, z, gx, gz) { const s = Math.sign(z - river(x)); if (s === Math.sign(gz - river(gx))) return null;
      const f = FORDS.reduce((a, b) => Math.abs(x - a) + Math.abs(gx - a) < Math.abs(x - b) + Math.abs(gx - b) ? a : b);
      return Math.abs(x - f) > 6 && Math.abs(z - river(x)) > 5 ? [f, river(f) + s * 17] : [f, river(f) - s * 16]; } },
};
let MAP = MAPS.maling; const setMap = id => { MAP = MAPS[id]; };
const road = z => MAP.road(z), height = (x, z) => MAP.height(x, z);
const halfWidth = z => 11 + 16 * smooth(58, 120, Math.abs(z));
function valley(x, z) {
  const d = Math.abs(x - road(z)), hw = halfWidth(z), t = smooth(hw, hw + 17, d);
  const n = Math.sin(x * .07 + z * .05) + Math.sin(x * .13 - z * .09 + 2) * .6 + Math.sin(z * .21 + x * .03) * .3;
  return .12 * n + t * (11.5 + n * 1.1) + smooth(68, 130, d) * (24 + n * 5);
}

/* 大地圖用的造價：[招募, 每回合維護]。精銳人數相同，但比較貴 */
const COST = { ji: [100, 20], nu: [120, 25], qi: [160, 50], che: [250, 70], jiji: [150, 32], wuzu: [210, 55], dao: [100, 20], dun: [110, 22], ruishi: [160, 42], xijia: [160, 44], jinnu: [250, 46], beidi: [220, 75], qishe: [200, 68] };
/* 第一關 */
const MALING = {
  map: 'maling', names: ['齊', '魏'], states: ['qi', 'wei'], torch: true,
  bounds: { x0: -72, x1: 72, z0: -120, z1: 112 },
  trap: { z0: -62, z1: 60 }, tree: { z: 40 },
  armies: [
    { side: 0, units: [
      { type: 'nu', name: '左弩', n: 92, files: 16, dx: -34.2, z: 2, face: 0 },
      { type: 'nu', name: '右弩', n: 92, files: 16, dx: 34.2, z: 8, face: Math.PI },
      { type: 'jiji', name: '技擊', n: 92, files: 11, dx: -41, z: -27, face: 0 },
      { type: 'ji', name: '右戟', n: 92, files: 11, dx: 41, z: -20, face: Math.PI },
      { type: 'ji', name: '堵口', n: 92, files: 13, dx: 0, z: 70, face: -Math.PI / 2 },
      { type: 'qi', name: '田忌', n: 44, files: 8, dx: -2, z: 89, face: -Math.PI / 2, general: '田忌' },
    ] },
    { side: 1, column: true, head: -70, space: 5, units: [
      { type: 'qi', name: '龐涓', n: 36, files: 6, general: '龐涓' },
      { type: 'wuzu', name: '武卒一', n: 92, files: 10 },
      { type: 'wuzu', name: '武卒二', n: 92, files: 10 },
      { type: 'ji', name: '魏戟一', n: 92, files: 10 },
      { type: 'nu', name: '魏弩', n: 92, files: 10 },
      { type: 'ji', name: '魏戟二', n: 92, files: 10 },
    ] },
  ],
};

/* 七國 */
const STATES = {
  qin:  { name: '秦', general: '白起', elite: 'ruishi', mount: 'che', trait: '軍功授爵', text: '銳士輕甲長劍。近戰每斬十六人，全軍攻擊加一，最多加十。' },
  chu:  { name: '楚', general: '項燕', elite: 'xijia', mount: 'che', trait: '帶甲百萬', text: '犀甲兵甲堅盾厚。比別國多帶一隊戟兵，但行動較慢。', extra: true, slow: .96 },
  qi:   { name: '齊', general: '田單', elite: 'jiji', mount: 'qi', trait: '技擊之士', text: '技擊攻擊犀利。佔優勢時士氣很穩，落下風就容易潰散。' },
  yan:  { name: '燕', general: '樂毅', elite: 'beidi', mount: 'che', trait: '北地騎兵', text: '北地騎兵衝鋒最猛，也不易潰散。步兵沒有特色，要靠騎兵決勝。' },
  zhao: { name: '趙', general: '李牧', elite: 'qishe', mount: 'qi', trait: '胡服騎射', text: '騎射能邊跑邊射，敵人靠近會自動拉開。近身很弱。' },
  wei:  { name: '魏', general: '吳起', elite: 'wuzu', mount: 'che', trait: '武卒', text: '武卒重甲持盾執戟，不易潰散，正面架得住騎兵衝鋒。側面和背後擋不到箭。' },
  han:  { name: '韓', general: '暴鳶', elite: 'jinnu', mount: 'qi', trait: '天下勁弩', text: '勁弩射程最遠、最準。近戰很弱，要有人擋在前面。' },
};
const FIELDS = { plain: { name: '平原', text: '左右各有一座小丘，佔高處有利。' }, pass: { name: '狹道', text: '中間兩山夾一口，人多也展不開。' }, river: { name: '渡河', text: '只有兩處淺灘好走，在深水裡很吃虧。' } };
/* 自由會戰的選兵：給一筆預算，照 COST 的招募價自己配。可選六種一般兵加本國特色兵，最多 MAX_UNITS 隊；主將隊免費必帶。
   步兵每隊人數一律相同，精銳貴在造價。隊伍寬度固定，人多往縱深排。 */
const FOOT = 80, MAX_UNITS = 10, BUDGETS = [1000, 1500, 1800], NUM = '一二三四五六七八九十';
const unitSize = t => TYPES[t].big ? 12 : t === 'qi' ? 40 : TYPES[t].cav ? 56 : FOOT;
const roster = id => ['ji', 'dao', 'dun', 'nu', 'qi', 'che', STATES[id].elite];
const armyCost = p => Object.entries(p).reduce((s, [t, n]) => s + COST[t][0] * n, 0);
/* 電腦的編制，也是「預設編制」：先湊齊各兵種，錢還夠就把重複的一般兵換成特色兵或車騎 */
function autoPicks(id, budget) {
  const S = STATES[id], order = ['dun', 'ji', 'dao', S.elite, 'nu', S.mount, S.elite, 'nu', 'ji', 'dao', S.elite, S.mount, 'dun'], p = {}; let left = budget, n = 0;
  for (let pass = 0; pass < 3; pass++) for (const t of order) if (n < MAX_UNITS && COST[t][0] <= left) { p[t] = (p[t] || 0) + 1; left -= COST[t][0]; n++; }
  /* 隊數滿了錢還有剩：先把重複的一般兵升成特色兵，再把重複的隊伍換成更貴的車騎，直到換不動。每種一般兵至少留一隊，特色兵至少留三隊（本來不到三隊就全留），車騎合計最多四隊（特色兵是騎兵的國家五隊）、戰車最多三隊，普通騎兵不加買。 */
  const cap = TYPES[S.elite].cav ? 5 : 4, cavs0 = () => Object.keys(p).reduce((s, t) => s + (TYPES[t].cav ? p[t] : 0), 0);
  for (const from of ['ji', 'dao', 'nu', 'dun']) { const d = COST[S.elite][0] - COST[from][0]; while (p[from] > 1 && d > 0 && d <= left && !(TYPES[S.elite].cav && cavs0() >= cap)) { p[from]--; p[S.elite]++; left -= d; } }      // 先把重複的一般兵升成特色兵
  const keep = Math.min(3, p[S.elite] || 0), cavs = () => Object.keys(p).reduce((s, t) => s + (TYPES[t].cav ? p[t] : 0), 0);
  for (let k = 0; k < 40; k++) { let best = null;
    for (const from of ['dun', 'dao', 'ji', 'nu', S.elite, 'qi']) for (const to of [S.elite, S.mount, 'che']) { const d = COST[to][0] - COST[from][0];
      if (to === from || d <= 0 || d > left || !(p[from] > (from === S.elite ? keep : from === 'qi' && to === 'che' && budget > 1500 ? 0 : 1))) continue;      // 軍費最高那檔，騎兵也可以全換成戰車
      if (TYPES[to].cav && (to !== S.elite && (p[to] || 0) >= (to === 'che' ? 3 : 1) || !TYPES[from].cav && cavs() >= cap)) continue;
      if (!best || d > best.d) best = { from, to, d }; }
    if (!best) break; p[best.from]--; p[best.to] = (p[best.to] || 0) + 1; left -= best.d; }
  return p;
}
/* 把一份編制排成陣：近戰步兵在前，弓弩在後，車騎放兩翼（步兵排不下才自己成排），主將殿後。全部以我方座標算，敵方鏡射。 */
function fieldArmy(id, side, picks) {
  const S = STATES[id], f = side ? -1 : 1, face = side ? Math.PI / 2 : -Math.PI / 2, out = [], list = [];
  for (const t of roster(id)) for (let i = 0; i < (picks[t] || 0) && list.length < MAX_UNITS; i++) list.push({ type: t });
  const seen = {}; for (const u of list) { const all = list.filter(v => v.type === u.type).length; seen[u.type] = (seen[u.type] || 0) + 1; u.name = TYPES[u.type].name + (all > 1 ? NUM[seen[u.type] - 1] : ''); }
  if (S.extra) list.push({ type: 'ji', name: '後戟' });
  for (const u of list) { const T = TYPES[u.type]; u.n = unitSize(u.type); u.files = T.big ? 3 : T.cav ? 7 : T.arm === 'bow' ? 20 : 11; u.w = u.files * T.gap; u.d = Math.ceil(u.n / u.files) * T.gap; }
  const melee = list.filter(u => !TYPES[u.type].cav && TYPES[u.type].arm !== 'bow'), shots = list.filter(u => TYPES[u.type].arm === 'bow'), cav = list.filter(u => TYPES[u.type].cav);
  const wings = [cav.splice(0, 1), cav.splice(0, 1)]; wings[0].push(...cav.splice(0, 1)); wings[1].push(...cav.splice(0, 1));      // 前四隊車騎分到左右兩翼，各自前後疊；再多的排在中央
  const rows = [], any = wings[0].length > 0, line = us => { let x = -us.reduce((s, u) => s + u.w + 2, -2) / 2; for (const u of us) { u.x = x + u.w / 2; x += u.w + 2; } rows.push(us); };
  while (melee.length) line(melee.splice(0, any ? 4 : 5)); while (shots.length) line(shots.splice(0, any ? 2 : 3)); while (cav.length) line(cav.splice(0, 4));
  const G = { type: 'qi', name: S.general, n: 32, files: 11, general: S.general, x: 0 }; G.w = G.files * TYPES.qi.gap; G.d = Math.ceil(G.n / G.files) * TYPES.qi.gap; rows.push([G]);
  const half = Math.max(...rows.map(r => r.reduce((s, u) => s + u.w + 2, -2) / 2)), deep = rows.map(r => Math.max(...r.map(u => u.d)));
  const total = Math.max(deep.reduce((s, d) => s + d + 3, -3), ...wings.map(c => c.reduce((s, u) => s + u.d + 3, -3))), z0 = clamp(FIELD.z - 4 - total, 40, 60);
  const put = (u, z) => out.push({ type: u.type, name: u.name, n: u.n, files: u.files, dx: u.x * f, z: (z + u.d / 2) * f, face, state: id, ...(u.general ? { general: u.general } : {}) });
  let z = z0; rows.forEach((r, i) => { for (const u of r) put(u, z); z += deep[i] + 3; });
  wings.forEach((c, i) => { let z = z0; for (const u of c) { u.x = (half + 3 + u.w / 2) * (i ? -1 : 1); put(u, z); z += u.d + 3; } });
  out.push(out.splice(out.findIndex(u => u.general), 1)[0]);      // 主將隊排在名單最後
  return { side, units: out };
}
const fieldScenario = (a, b, map, opt = {}) => { const budget = opt.budget || BUDGETS[1], picks = opt.picks || [];
  return { field: true, map, budget, names: [STATES[a].name, STATES[b].name], states: [a, b], bounds: { x0: -FIELD.x, x1: FIELD.x, z0: -FIELD.z, z1: FIELD.z }, armies: [fieldArmy(a, 0, picks[0] || autoPicks(a, budget)), fieldArmy(b, 1, picks[1] || autoPicks(b, budget))] }; };

function slotPos(i, n, x, z, a, files, gap) {
  const ranks = Math.ceil(n / files), rank = Math.floor(i / files);
  const inRank = rank === ranks - 1 ? n - rank * files : files;
  const side = (i % files - (inRank - 1) / 2) * gap, fwd = ((ranks - 1) / 2 - rank) * gap;
  const c = Math.cos(a), s = Math.sin(a);
  return [x + c * fwd - s * side, z + s * fwd + c * side];
}
function assignSlots(u) {
  const c = Math.cos(u.a), s = Math.sin(u.a), out = [];
  const m = u.men.slice().sort((p, q) => (q.x * c + q.z * s) - (p.x * c + p.z * s));
  for (let i = 0; i < m.length; i += u.files)
    out.push(...m.slice(i, i + u.files).sort((p, q) => (-p.x * s + p.z * c) - (-q.x * s + q.z * c)));
  u.men = out;
}
const roadAngle = z => Math.atan2(1, (road(z + 2) - road(z - 2)) / 4);   // 沿路向南

function createBattle(sc) {
  setMap(sc.map);
  const w = { sc, merit: [0, 0], orderT: 0, t: 0, tick: 0, units: [], men: [], arrows: [], events: [], cells: new Map(), sprung: !!sc.field, trapped: 0, over: null, log: { kills: [0, 0], shots: 0, hits: 0 } };
  for (const army of sc.armies) {
    let z = army.head;
    for (const s of army.units) {
      const T = s.general ? GUARD : TYPES[s.type], depth = Math.ceil(s.n / s.files) * T.gap; let x, a;
      if (army.column) { z -= depth / 2; x = road(z); a = roadAngle(z); } else { z = s.z; x = (sc.field ? 0 : road(z)) + s.dx; a = s.face; }
      const u = { side: army.side, type: s.type, T, name: s.name, n0: s.n, files: s.files, x, z, a, men: [], goal: null, foe: null, stress: 0, morale: 100, rout: false, busy: 0, cx: x, cz: z,
        state: s.state || sc.states[army.side], hidden: !sc.field && army.side === 0, march: !!army.column, fire: sc.field || army.side === 1, wait: 0, ai: !sc.field && army.side === 1, cmd: !!sc.field && army.side === 1, slow: STATES[s.state]?.slow || 1, think: 0, auto: false, low: 0, routT: 0, rallied: false, ammo: T.ammo ? T.ammo * s.n : 0, general: s.general || null, marchZ: z };
      for (let i = 0; i < s.n; i++) {
        const [mx, mz] = slotPos(i, s.n, x, z, a, s.files, T.gap), h = height(mx, mz);
        const m = { u, id: w.men.length, x: mx, z: mz, h, px: mx, pz: mz, ph: h, a, hp: T.hp, cd: Math.random() * 1.5, foe: null, att: 0, swing: 0, walk: 0, v: 0, dead: 0, lead: !!s.general && i === 1 };
        if (m.lead) m.hp = 420;
        u.men.push(m); w.men.push(m);
      }
      w.units.push(u);
      if (army.column) z -= depth / 2 + army.space;
    }
  }
  w.total = [0, 1].map(t => w.men.filter(m => m.u.side === t).length); w.power = [0, 1].map(t => strength(w, t)); w.broken = [0, 0];
  return w;
}

/* 命令 */
function reveal(w, u) { if (u.hidden) { u.hidden = false; } }
function orderMove(w, u, x, z, a, files, next) {
  if (u.rout) return; u.kiting = false; if (!next) u.queue = [];
  if (hyp(u.x - u.cx, u.z - u.cz) > 5) { u.x = u.cx; u.z = u.cz; } const b = w.sc.bounds;
  u.foe = null; u.goal = { x: clamp(x, b.x0 + 4, b.x1 - 4), z: clamp(z, b.z0 + 4, b.z1 - 4) };
  if (a != null) u.a = a; if (files) u.files = clamp(files, 3, Math.max(3, Math.ceil(u.men.length / 2)));
  assignSlots(u);
}
function orderAttack(w, u, foe) {
  if (u.rout || foe.rout) return;
  u.goal = null; u.queue = []; u.kiting = false; u.foe = foe; u.march = false; u.a = Math.atan2(foe.cz - u.cz, foe.cx - u.cx); assignSlots(u);
}
function orderHold(u) { if (u.rout) return; u.queue = []; u.kiting = false; u.goal = u.foe = null; u.x = u.cx; u.z = u.cz; assignSlots(u); }
const dist = (u, v) => hyp(u.cx - v.cx, u.cz - v.cz);
function nearestFoe(w, u, spread) {
  let best = null, bd = 1e9;
  for (const v of w.units) if (v.side !== u.side && !v.rout && v.men.length && !v.hidden) {
    let d = dist(u, v); if (spread) for (const o of w.units) if (o !== u && o.foe === v) d += 16;
    if (d < bd) { bd = d; best = v; }
  }
  return best;
}
/* 伏擊發動。order 為 true 代表玩家下令，false 代表被魏軍發現 */
function spring(w, order) {
  if (w.sprung) return; w.sprung = true; w.byOrder = order; w.trappedAt = w.trapped;
  for (const u of w.units) {
    if (u.side === 0) { u.hidden = false; u.fire = true; if (!order) u.stress += 3; if (u.T.range) for (const m of u.men) m.cd = (order ? .15 : 2) + Math.random() * .7; continue; }
    const inside = u.cz > w.sc.trap.z0;
    u.stress += (inside ? 24 : 6) * (order ? 1 : .4) * (u.T.steady || 1) * (u.general ? .6 : 1);
    u.wait = order ? (inside ? 9 : 4) + Math.random() * 3 : 4; u.march = false; u.x = u.cx; u.z = u.cz;
  }
  w.events.push({ k: 'spring', order });
}

const key = (x, z) => (Math.floor(x / CELL) + 200) * 1000 + Math.floor(z / CELL) + 200;

function stepUnit(w, u) {
  const n = u.men.length; let sx = 0, sz = 0, busy = 0;
  for (const m of u.men) { sx += m.x; sz += m.z; if (m.foe) busy++; }
  u.cx = sx / n; u.cz = sz / n; u.busy = busy;
  u.stress *= Math.exp(-DT * PACE.calm);
  const firm = u.general && u.men.some(m => m.lead) ? PACE.guard : 1;      // 主將還在，親衛不輕易退
  u.morale = clamp(100 - ((1 - n / u.n0) * PACE.loss + Math.min(u.stress, PACE.cap)) * firm - w.broken[u.side], 0, 100);
  u.low = u.morale < PACE.routAt ? u.low + DT : 0;          // 士氣見底要撐過幾秒才會真的潰逃
  if (!u.rout && u.low > PACE.routHold) {
    u.rout = true; u.routT = 0; u.march = false; u.goal = u.foe = null; w.events.push({ k: 'rout', u });
    for (const v of w.units) if (v !== u && v.side === u.side && dist(u, v) < 45) v.stress += 8 * (v.T.steady || 1);
  }
  if (u.rout) {                                          // 逃遠了，還有足夠的人，就重整一次
    u.routT += DT; const f = nearestFoe(w, u);
    if (!u.rallied && u.routT > PACE.rallyWait && n > u.n0 * .2 && n > 5 && (!f || dist(u, f) > PACE.rallyDist)) {
      u.rout = false; u.rallied = true; u.low = 0; u.stress = Math.min(u.stress, 8); u.x = u.cx; u.z = u.cz; u.files = Math.min(u.files, Math.max(3, Math.ceil(n / 3)));
      if (f) u.a = Math.atan2(f.cz - u.cz, f.cx - u.cx); assignSlots(u); w.events.push({ k: 'rally', u });
    }
    return;
  }
  const T = u.T; let gx, gz, face = null;
  if (u.wait > 0) { u.wait -= DT; if (!busy) return; }
  if (u.march) {                                         // 沿山道行軍
    u.marchZ += 3.1 * DT; u.z = u.marchZ; u.x = road(u.z); u.a = roadAngle(u.z); return;
  }
  if (u.foe && (u.foe.rout || !u.foe.men.length)) { u.foe = null; orderHold(u); }
  if ((u.ai || u.auto) && w.sprung && (u.think -= DT) < 0) { u.think = 1; if (!u.foe) { const f = nearestFoe(w, u, true); if (f) { if (u.ai && !T.range && u.files < 8) u.files = Math.min(10, Math.ceil(Math.sqrt(n * 1.6))); orderAttack(w, u, f); } } }
  if (T.kite && u.ammo > 0 && w.tick % 15 === 0 && !u.stand && (!u.goal || u.kiting)) {      // 騎射：敵人靠近就拉開
    const f = nearestFoe(w, u);
    if (f && !f.T.cav && dist(u, f) < 25) { const b = w.sc.bounds, k = hyp(u.cx - f.cx, u.cz - f.cz) || 1; let ax = u.cx + (u.cx - f.cx) / k * 26, az = u.cz + (u.cz - f.cz) / k * 26;
      if (ax < b.x0 + 8 || ax > b.x1 - 8) az += Math.sign(u.cz - f.cz || 1) * 22; if (az < b.z0 + 8 || az > b.z1 - 8) ax += (u.cx > 0 ? -1 : 1) * 40;
      u.goal = { x: clamp(ax, b.x0 + 8, b.x1 - 8), z: clamp(az, b.z0 + 8, b.z1 - 8) }; u.kiting = true; u.foe = null; }
  }
  if (u.foe) {
    gx = u.foe.cx; gz = u.foe.cz;
    const want = Math.atan2(gz - u.cz, gx - u.cx);
    if (busy < 3 && Math.abs(angDiff(want - u.a)) > .3) { u.a = want; assignSlots(u); }
    if (T.range && u.ammo > 0 && dist(u, u.foe) < T.range * .8) { u.x += (u.cx - u.x) * .02; u.z += (u.cz - u.z) * .02; return; }
  } else if (u.goal) { gx = u.goal.x; gz = u.goal.z; } else return;
  const via = busy < 3 && MAP.route && MAP.route(u.x, u.z, gx, gz), end = !via; if (via) [gx, gz] = via;
  const dx = gx - u.x, dz = gz - u.z, d = hyp(dx, dz), lag = hyp(u.x - u.cx, u.z - u.cz);
  const v = (u.foe && busy > 2 ? .7 : T.speed * PACE.move * .88) * (lag > (T.big ? 9 : 4.5) ? .3 : 1) * u.slow * (MAP.woods ? woodSpeed(T, u.x, u.z) : 1) * DT;
  if (d <= v) { u.x = gx; u.z = gz; if (end) { u.goal = null; const q = u.queue && u.queue.shift(); if (q) orderMove(w, u, q.x, q.z, q.a, 0, true); } } else { u.x += dx / d * v; u.z += dz / d * v; }
}

function findFoe(w, m, sight) {
  let best = null, bs = 1e9; const r = Math.ceil(sight / CELL);
  for (let i = -r; i <= r; i++) for (let j = -r; j <= r; j++) {
    const c = w.cells.get(key(m.x + i * CELL, m.z + j * CELL)); if (!c) continue;
    for (const o of c) {
      if (o.u.side === m.u.side || o.hp <= 0) continue;
      const d = hyp(o.x - m.x, o.z - m.z);
      if (d > sight || (o.u.rout && d > m.u.T.reach + .5)) continue;
      const s = d + o.att * .6; if (s < bs) { bs = s; best = o; }
    }
  }
  return best;
}
const side3 = (o, x, z) => { const c = Math.cos(Math.atan2(z - o.z, x - o.x) - (o.u.rout ? o.a : o.u.a)); return c > .45 ? 0 : c > -.55 ? 1 : 2; };

function hurt(w, o, dmg, dir, by) {
  o.hp -= dmg; const u = o.u;
  let k = dir === 0 ? 0 : dir === 1 ? 62 : 95; if (by === 'arrow') k = k * .4 + 12;
  const ratio = w.ratio || 1, adv = u.side ? 1 / ratio : ratio;
  k *= dmg / u.T.hp * 2.6 * (u.general ? .6 : 1);
  u.stress += k / u.n0 * (u.T.steady || 1) * (u.T.fickle ? (adv > 1 ? .55 : 1.35) : 1);
  if (o.hp <= 0 && !o.dead) {
    o.dead = w.t; w.log.kills[1 - u.side]++;
    if (o.lead) { w.events.push({ k: 'general', u }); for (const v of w.units) if (v.side === u.side) v.stress += (v === u ? 40 : 18) * (v.T.steady || 1); }
  }
}
function strike(w, m, o, again) {
  const A = m.u.T, D = o.u.T, dir = side3(o, m.x, m.z), up = clamp((m.h - o.h) * 7, -12, 12);
  const wet = MAP.deep, merit = m.u.state === 'qin' ? Math.min(10, w.merit[m.u.side] / 16) : 0;
  const ch = clamp(35 + A.atk + merit - (wet ? wet(m.x, m.z) * 10 - wet(o.x, o.z) * 14 : 0) + up + (m.lead ? 25 : 0) - D.def * [1, .4, .2][dir], 8, 92);
  const rush = A.cav && m.v > 4.5, trees = rush && MAP.woods ? Math.max(wood(m.x, m.z), wood(o.x, o.z)) : 0;
  const charge = rush ? woodCharge(chargeOf(A, D, dir), trees) : 1, braced = rush && charge < (A.charge || 2) - .2;
  m.swing = 1; m.cd = PACE.swing * (.8 + Math.random() * .4);
  if (Math.random() * 100 > ch && (!rush || braced)) return;                 // 衝鋒必中，除非撞上正面架好的槍矛，或在樹林裡
  if (rush) o.u.stress += 32 * charge * (A.big ? 3 : 1) / o.u.n0;
  hurt(w, o, PACE.melee * A.dmg * (.8 + Math.random() * .4) * (1 - D.armor) * charge * edge(A, D), dir, 'melee');
  if (o.hp <= 0) w.merit[m.u.side]++;
  if (A.sweep && !again) { let k = A.sweep - 1; const c = w.cells.get(key(o.x, o.z)); if (c) for (const q of c) if (k > 0 && q !== o && q.u.side !== m.u.side && q.hp > 0 && hyp(q.x - m.x, q.z - m.z) < A.reach + 1.2) { k--; strike(w, m, q, true); } }
  w.events.push({ k: 'hit', x: o.x, z: o.z, h: o.h });
}
function shoot(w, m, v) {
  const o = v.men[Math.floor(Math.random() * v.men.length)], d = hyp(o.x - m.x, o.z - m.z), T = d / 48 + .12;
  const s = (.45 + d * .026) * (m.u.T.sharp || 1), tx = o.x + (o.x - o.px) / DT * T * .8 + gauss() * s, tz = o.z + (o.z - o.pz) / DT * T * .8 + gauss() * s;
  w.arrows.push({ x0: m.x, z0: m.z, h0: m.h + 1.5, x: tx, z: tz, h: height(tx, tz), t: 0, T, arc: .4 + d * .045, side: m.u.side, dmg: m.u.T.bolt * PACE.bolt });
  m.u.ammo--; m.swing = 1; m.cd = PACE.reload * (.85 + Math.random() * .3); m.a = Math.atan2(o.z - m.z, o.x - m.x); w.log.shots++; w.events.push({ k: 'shot' });
}
function land(w, r) {
  if (MAP.woods && Math.random() < GROVE.cover * wood(r.x, r.z)) return;      // 被樹擋掉
  let best = null, bd = 1.0;
  for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) {
    const c = w.cells.get(key(r.x + i * CELL, r.z + j * CELL)); if (!c) continue;
    for (const o of c) if (o.u.side !== r.side && o.hp > 0) { const d = hyp(o.x - r.x, o.z - r.z) / (o.u.T.big ? 2.8 : o.u.T.cav ? 1.4 : 1); if (d < bd) { bd = d; best = o; } }
  }
  if (!best) { w.events.push({ k: 'stick', r }); return; }
  const D = best.u.T, dir = side3(best, r.x0, r.z0);
  if (dir === 0 && Math.random() < (D.block || 0)) { w.events.push({ k: 'block', x: best.x, z: best.z, h: best.h }); return; }
  if (w.sc.trap && best.h > 8 && Math.random() < .35) { w.events.push({ k: 'stick', r }); return; }   // 山上有林木掩護
  w.log.hits++; hurt(w, best, r.dmg * (.8 + Math.random() * .4) * (1 - D.armor * .5) * (best.lead ? .6 : 1), dir, 'arrow');
  w.events.push({ k: 'hit', x: best.x, z: best.z, h: best.h });
}
const strength = (w, side) => { let k = 0; for (const m of w.men) if (m.u.side === side && !m.u.rout) k += m.hp; return k; };
/* 自由會戰的敵將：先整隊推進，接近後步兵接戰，騎兵和戰車繞側面找弩兵 */
function command(w, side) {
  const mine = w.units.filter(u => u.side === side && u.cmd && !u.rout && u.men.length), foes = w.units.filter(u => u.side !== side && !u.rout && u.men.length); if (!mine.length || !foes.length) return;
  let near = 1e9; for (const u of mine) if (!u.T.cav) for (const v of foes) near = Math.min(near, dist(u, v));
  const lost = w.units.filter(u => u.side === side && u.rout).length, f = side ? 1 : -1, C = (w.plan ||= [{}, {}])[side];
  if (!C.go && (near < 72 || w.t > 75)) C.go = w.t;
  for (const u of mine) {
    if (u.foe || u.busy > 2) continue;
    if (!C.go) { if (!u.goal) { const v = nearestFoe(w, u); if (!u.T.cav || u.general) orderMove(w, u, u.cx, u.cz + f * 12, side ? Math.PI / 2 : -Math.PI / 2); else if (v && dist(u, v) < 34) orderAttack(w, u, v); else if (u.T.kite && v) orderAttack(w, u, v); } continue; }
    if (u.general) { if (w.t - C.go > 32 || lost > 1) { const v = nearestFoe(w, u, true); if (v) orderAttack(w, u, v); } continue; }
    if (u.T.cav && !u.T.kite) {
      if (u.goal) { const v = nearestFoe(w, u); if (v && dist(u, v) < 22) orderAttack(w, u, v); continue; }
      const t = foes.filter(v => v.T.range && !v.T.cav && !v.T.mixed).sort((a, b) => dist(u, a) + 60 * wood(a.cx, a.cz) - dist(u, b) - 60 * wood(b.cx, b.cz))[0] || nearestFoe(w, u, true);
      if (!u.flanked && w.sc.map !== 'pass') { u.flanked = true; const sx = u.cx < 0 ? -1 : 1; orderMove(w, u, sx * 80, t.cz - f * 4, side ? Math.PI / 2 : -Math.PI / 2); } else orderAttack(w, u, t);
      continue;
    }
    const v = nearestFoe(w, u, !u.T.range); if (v) orderAttack(w, u, v);
  }
}
function removeMan(m) {
  const u = m.u, a = u.men; let k = a.indexOf(m); if (k < 0) return;
  while (k + u.files < a.length) { a[k] = a[k + u.files]; k += u.files; }
  a.splice(k, 1);
}

function moveMan(m, tx, tz, sp) {
  const dx = tx - m.x, dz = tz - m.z, d = hyp(dx, dz); if (d < .06) return d;
  let v = Math.min(sp * DT, d * .16);
  const nx = m.x + dx / d * v, nz = m.z + dz / d * v, nh = height(nx, nz);
  const slope = (nh - m.h) / v, f = clamp(1 - slope * .75, .4, 1.15) * m.u.slow * (MAP.deep ? 1 - .6 * MAP.deep(m.x, m.z) : 1) * (MAP.woods ? woodSpeed(m.u.T, m.x, m.z) : 1);
  m.x += dx / d * v * f; m.z += dz / d * v * f; return d;
}

function step(w) {
  w.t += DT; w.tick++; w.cells.clear();
  const alive = [0, 0]; let trapped = 0;
  for (const m of w.men) {
    m.px = m.x; m.pz = m.z; m.ph = m.h; m.att = 0; if (!m.u.rout) alive[m.u.side]++;
    if (w.sc.trap && m.u.side && m.z > w.sc.trap.z0) trapped++;
    const k = key(m.x, m.z), c = w.cells.get(k); c ? c.push(m) : w.cells.set(k, [m]);
  }
  w.alive = alive; w.trapped = trapped; w.ratio = (alive[0] / w.total[0]) / Math.max(.01, alive[1] / w.total[1]);
  for (const m of w.men) if (m.foe) m.foe.att++;
  for (const u of w.units) if (u.men.length) stepUnit(w, u);
  if (w.sc.field && w.tick % 30 === 0) { for (const s of [0, 1]) command(w, s);
    /* 收尾：兵力（以生命計，不算潰逃的）剩不到一成半，對方又有兩倍半以上，殘部每秒多掉 4 點士氣，免得滿場追幾輛戰車 */
    const p = [strength(w, 0), strength(w, 1)]; for (const s of [0, 1]) w.broken[s] = p[s] < w.power[s] * .15 && p[1 - s] > p[s] * 2.5 ? w.broken[s] + 4 : Math.max(0, w.broken[s] - 4); }

  if (!w.sprung) outer: for (const u of w.units) if (u.side === 0 && u.hidden) for (const v of w.units) if (v.side && v.men.length) {
    const lead = v.men[0], see = u.goal ? 44 : 24;
    if (hyp(lead.x - u.cx, lead.z - u.cz) < see || hyp(v.cx - u.cx, v.cz - u.cz) < see) { spring(w, false); break outer; }
  }

  for (const u of w.units) {
    const n = u.men.length, T = u.T; if (!n) continue;
    const moving = !!u.goal, ranged = T.range && u.ammo > 0;
    const sight = u.march || u.hidden ? 0 : moving ? T.reach : u.foe && !ranged ? 9.5 : u.busy > 2 ? 5.5 : 4;
    let ex = 0, ez = 0;
    if (u.rout) {
      const f = nearestFoe(w, u); if (f) { ex = u.cx - f.cx; ez = u.cz - f.cz; const l = hyp(ex, ez) || 1; ex /= l; ez /= l; }
      const hz = u.cz + (u.side ? -14 : 14); ex += (road(hz) - u.cx) * .06; ez += u.side ? -1.3 : 1.3; const l = hyp(ex, ez) || 1; ex /= l; ez /= l;
    }
    let mark = null;
    if (ranged && u.fire && (!moving || T.kite) && w.sprung && u.wait <= 0 && u.busy < Math.max(3, n * .12)) {      // 被近身纏住（一成多的人在肉搏）就放不了箭
      if (u.foe && dist(u, u.foe) < T.range) mark = u.foe; else { const f = nearestFoe(w, u); if (f && dist(u, f) < T.range) mark = f; }
      if (mark && !u.foe && !moving && u.busy < 3) { const want = Math.atan2(mark.cz - u.cz, mark.cx - u.cx); if (Math.abs(angDiff(want - u.a)) > 1.15) { u.a = want; assignSlots(u); } }
    }
    for (let i = 0; i < n; i++) {
      const m = u.men[i]; m.cd -= DT; m.swing = Math.max(0, m.swing - DT * 3);
      if (u.rout) { m.foe = null; moveMan(m, m.x + ex * 9, m.z + ez * 9, T.speed * 1.15); m.a += angDiff(Math.atan2(ez, ex) - m.a) * .2; continue; }
      if (m.foe && (m.foe.hp <= 0 || m.foe.gone)) m.foe = null;
      if ((m.id + w.tick) % 7 === 0) m.foe = sight ? findFoe(w, m, sight) : null;
      let look = null, tx, tz, sp = T.speed * PACE.move * 1.25;
      if (m.foe) {
        const dx = m.foe.x - m.x, dz = m.foe.z - m.z, d = hyp(dx, dz); look = Math.atan2(dz, dx);
        if (d < T.reach + (m.foe.u.T.cav ? .5 : 0)) { if (m.cd <= 0) strike(w, m, m.foe); if (!moving) { m.a += angDiff(look - m.a) * .3; continue; } }
        tx = m.foe.x; tz = m.foe.z; sp = T.speed * PACE.move * (T.cav ? 1 : .8);
      } else if (mark && m.cd <= 0) shoot(w, m, mark);
      if (!m.foe || moving) { [tx, tz] = slotPos(i, n, u.x, u.z, u.a, u.files, T.gap); }
      const d = moveMan(m, tx, tz, sp);
      const want = look ?? (d > 1.6 ? Math.atan2(tz - m.z, tx - m.x) : mark ? Math.atan2(mark.cz - m.z, mark.cx - m.x) : u.a);
      m.a += angDiff(want - m.a) * .16;
    }
  }

  for (const m of w.men) { const id = m.id, body = m.u.T.body, mm = m.u.T.big ? 20 : 1;
    for (let i = -1; i <= 1; i++) for (let j = -1; j <= 1; j++) {
      const c = w.cells.get(key(m.x + i * CELL, m.z + j * CELL)); if (!c) continue;
      for (let k = 0; k < c.length; k++) { const o = c[k]; if (o.id <= id) continue;
        const dx = o.x - m.x, dz = o.z - m.z, q = dx * dx + dz * dz; if (q > 23.04 || q === 0) continue;      // 23.04：兩輛戰車碰在一起的距離平方，再遠就不必查身形
        const T = o.u.T, B = body + T.body; if (q > B * B) continue;
        const d = Math.sqrt(q), p = (B - d) / d * .8, mo = T.big ? 20 : 1, pm = p * mo / (mm + mo), po = p * mm / (mm + mo);   // 戰車重得多：人和馬擠上來，讓開的是他們
        m.x -= dx * pm; m.z -= dz * pm; o.x += dx * po; o.z += dz * po;
      }
    } }

  for (const r of w.arrows) if ((r.t += DT) >= r.T) { r.done = true; land(w, r); }
  if (w.arrows.length && w.arrows.some(r => r.done)) w.arrows = w.arrows.filter(r => !r.done);

  const b = w.sc.bounds; let changed = false;
  for (const m of w.men) {
    if (m.u.rout) { if (m.z < b.z0 - 55 || m.z > b.z1 + 30 || Math.abs(m.x) > Math.max(105, b.x1 + 21)) m.gone = true; }
    else if (!m.u.march) { m.x = clamp(m.x, b.x0, b.x1); if (m.u.side === 0 || w.sc.field) m.z = clamp(m.z, b.z0, b.z1); }      // 自由會戰兩軍都不能出界；馬陵的魏軍是從界外走進來的
    m.h = height(m.x, m.z); const v = hyp(m.x - m.px, m.z - m.pz) / DT; m.v += (v - m.v) * .2; m.walk += v * DT * (m.u.T.cav ? 1.5 : 2.6);
    if (m.hp <= 0 || m.gone) { removeMan(m); changed = true; }
  }
  if (changed) w.men = w.men.filter(m => m.hp > 0 && !m.gone);
  if (!w.over) { const l = [0, 1].map(t => w.units.some(u => u.side === t && !u.rout && u.men.length)); if (!l[0] || !l[1]) { w.over = l[0] ? 'win' : 'lose'; w.events.push({ k: 'over' }); } }
}

/* 給之後的大地圖用：打完把倖存者交回去 */
function battleResult(w) {
  const units = s => w.units.filter(u => u.side === s).map(u => ({ type: u.type, name: u.name, start: u.n0, left: u.men.length, routed: u.rout, general: u.general, generalAlive: u.general ? u.men.some(m => m.lead) : null }));
  return { winner: w.over === 'win' ? 0 : w.over === 'lose' ? 1 : null, seconds: Math.round(w.t), trapped: w.trappedAt || 0, armies: [units(0), units(1)] };
}
if (typeof module !== 'undefined') module.exports = { BUDGETS, MAX_UNITS, roster, armyCost, autoPicks, unitSize, edge, chargeOf, COUNTER, GUARD, COST, STATES, FIELDS, fieldScenario, setMap, FIELD, WOODS, GROVE, wood, woodCharge, DT, TYPES, MALING, createBattle, step, spring, orderMove, orderAttack, orderHold, nearestFoe, battleResult, height, road };
