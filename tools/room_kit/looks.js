// The three candidate looks (palette + shading), the times of day, the weathers, and the sample room.
(function (root) {
'use strict';
const E3 = root.ENV3;
const FIXED = { ne0: '#c4708f', ne1: '#6aa79b', wr0: '#96303e', wr1: '#e2504c' };
function pal(r) { const m = Object.assign({}, FIXED); for (const k in r) r[k].forEach((h, i) => m[k + i] = h); return m; }

const LOOKS = {
  hush: {
    name: 'Hush', refs: 'Rain World × Sword & Sworcery',
    pitch: 'Tone first. Muted, deep colour with heavy ordered dither and thick air. Big quiet shapes; the brass enemies are the warmest thing on screen.',
    gains: 'Strongest mood and depth. Dither gives soft gradients on plain walls without adding texture.',
    risks: 'Low environment contrast can turn murky at night or in mist; small dark enemies need their outline.',
    palette: pal({
      tw: ['#0b0e12', '#131920', '#1c242c', '#27313a', '#36424a', '#4b575c', '#66716f', '#8a938a'],
      br: ['#1d150f', '#2f2218', '#463223', '#61452d', '#83603a', '#ad8551', '#d4b47d'],
      mo: ['#0c1310', '#141f19', '#1d2c23', '#2a3c2e', '#3c4f39', '#55634a'],
      co: ['#20242a', '#2c3238', '#3b4247', '#4d5457', '#64696a', '#80847f'],
      ru: ['#30201c', '#4e2f28', '#704234'],
      le: ['#2b4231', '#3b573c', '#526e47', '#728858', '#9ba477'],
      bl: ['#5e4250', '#7d5764', '#9e737c', '#bd9696', '#d8bcb3'],
      pa: ['#475465', '#647383', '#8c999f', '#bcc4bf'],
      pe: ['#7f5446', '#9d6f5a', '#bc9273', '#d8b99a'] }),
    shade: { light: [.92, 1.04, 1], retro: { k: 1.9, bias: -.05, tint: .42 }, dither: 1, aoK: .62, aoMin: .2, soft: 3, sat: .9, edge: false, fog: 1.25 },
  },
  stone: {
    name: 'Soft Stone', refs: 'Fez × Tunic',
    pitch: 'Shading first. Smooth, darker planes with soft gradient light and violet shadows, crisp lit top edges, and dither only where light changes.',
    gains: 'Clean forms that read well in 3D; light and shadow do the work, so walls can stay almost bare.',
    risks: 'Can drift toward pretty and calm; needs the mist and weather to keep the melancholy.',
    palette: pal({
      tw: ['#13111f', '#1c192e', '#272340', '#353052', '#474166', '#5e587d', '#7b779a', '#a09fba'],
      br: ['#271a17', '#40281f', '#5f3a28', '#835334', '#a97244', '#cc9a5c', '#e9c88c'],
      mo: ['#101c1c', '#172a28', '#213b36', '#2e4f45', '#416453', '#5a7b60'],
      co: ['#26283a', '#34364b', '#46475d', '#5a5a70', '#727084', '#908c9c'],
      ru: ['#371e27', '#572c33', '#7d4142'],
      le: ['#2a4c40', '#3b634d', '#527e5e', '#719a6e', '#9fb985'],
      bl: ['#7c4b67', '#9f647e', '#c28797', '#dfb0b3', '#f1d6cd'],
      pa: ['#55659a', '#7889b5', '#a2b2d0', '#cfd7e6'],
      pe: ['#9c6459', '#bf826c', '#d9a888', '#eecdaf'] }),
    shade: { light: [1.02, .9, 1.12], retro: { k: 1.45, bias: .1, tint: .7 }, dither: .4, aoK: .85, aoMin: .24, soft: 6, sat: 1, edge: true, fog: .85 },
  },
  drift: {
    name: 'Drift', refs: 'Hyper Light Drifter, quieter',
    pitch: 'Readability first. Fewer, flatter value steps with hard edges and no dither, deep blue-violet darks, teal foliage and a few strong warm accents.',
    gains: 'The clearest combat read: flat fields of value make silhouettes and telegraphs pop.',
    risks: 'Hard steps can look graphic rather than lit, and saturated accents fight the melancholy if overused.',
    palette: pal({
      tw: ['#0b0916', '#141027', '#1d1838', '#29234b', '#383161', '#4c4578', '#676293', '#8c89b0'],
      br: ['#241411', '#3f2019', '#653222', '#91492c', '#bd6a37', '#e29355', '#f4c486'],
      mo: ['#09181b', '#0e2729', '#153936', '#1e4d46', '#2a6355', '#3c7c66'],
      co: ['#1b2130', '#252e43', '#323f57', '#44536d', '#5a6b85', '#788aa0'],
      ru: ['#371325', '#5d1e37', '#872d45'],
      le: ['#1d5450', '#266c60', '#37876c', '#56a378', '#87c28a'],
      bl: ['#833a67', '#ad5084', '#d077a0', '#e5a1ba', '#f3cfd6'],
      pa: ['#3c5b94', '#5680b6', '#82add2', '#bfdbea'],
      pe: ['#a8565a', '#cb776a', '#e8a287', '#f5cbad'] }),
    shade: { light: [.86, .97, 1.18], retro: { k: 1.25, bias: .1, tint: .58 }, dither: 0, aoK: .5, aoMin: .32, soft: 1, sat: 1.05, edge: true, fog: .7 },
  },
};

// sun dir points toward the light; screen-left on the floor is (-x, +y), screen-right is (+x, -y)
const TIMES = {
  morning: { name: 'Morning', sun: [-.6, .3, .5], sunCol: [1.05, .86, .62], amb: [.34, .4, .54], sky: ['pa0', 'pa1', 'pa2', 'pe2', 'pe3'], fogKey: 'pa1', lamps: 0, lit: .04, far: ['pa0', 'tw5', 'tw4'] },
  overcast: { name: 'Overcast', sun: [.2, .35, .9], sunCol: [.4, .42, .42], amb: [.62, .64, .68], sky: ['co4', 'co5', 'pa2', 'pa3'], fogKey: 'co4', lamps: .3, lit: .06, far: ['co3', 'co2', 'co1'] },
  dusk: { name: 'Dusk', sun: [.62, -.42, .34], sunCol: [1.2, .66, .46], amb: [.32, .29, .5], sky: ['tw2', 'tw4', 'bl0', 'pe0', 'pe1', 'pe2'], fogKey: 'tw4', lamps: 1, lit: .14, far: ['tw4', 'tw3', 'tw2'] },
  night: { name: 'Night', sun: [-.3, .45, .8], sunCol: [.16, .2, .34], amb: [.15, .17, .29], sky: ['tw0', 'tw1', 'tw2', 'tw3'], stars: .012, fogKey: 'tw2', lamps: 1.7, lit: .26, far: ['tw2', 'tw1', 'tw0'] },
};
const WEATHERS = {
  clear: { name: 'Clear' },
  mist: { name: 'Mist', fogA: .32, fogKd: 2.2, amb: 1.05 },
  rain: { name: 'Rain', amb: .85, sun: .45, wet: true },
  wind: { name: 'Dust wind', fogA: .1 },
  snow: { name: 'First snow', snow: .45, amb: 1.08, sun: .8 },
};

// ---------- the sample room: the Busker's Steps (low city), one combat plaza ----------
// floor x 0..18, y 0..17 at z 0. Back right: an arcaded facade, open to the upper city past x 9.5.
// Back left: a terrace 3 m up, reached by a broad stair. Front right: the parapet and a drop to the lower city.
const SODIUM = E3.hexF('#ffb45c'), WARM = E3.hexF('#ffc98a'), PIANO = E3.hexF('#ffd9a0');
function room(det, time) {
  const T = TIMES[time], lampOn = T.lamps > 0.25, boxes = [], sprites = [], wires = [], lights = [];
  const B = o => boxes.push(o), Sp = o => sprites.push(o);
  // ground and terraces
  B({ x0: 0, y0: 0, x1: 18, y1: 17, z0: -14, z1: 0, top: 'paving', sx: 'retain', sy: 'retain', grime: false, seed: 4 });
  B({ x0: -7, y0: 0, x1: 0, y1: 6, z0: -1, z1: 3, top: 'paving', sx: 'retain', sy: 'retain', vines: .5, seed: 9 });
  B({ x0: -7, y0: 10.5, x1: 0, y1: 17, z0: -1, z1: 3, top: 'paving', sx: 'retain', sy: 'retain', vines: .5, seed: 10 });
  for (let k = 0; k < 8; k++) B({ x0: -4 + k * .5, x1: -3.5 + k * .5, y0: 6, y1: 10.5, z0: -1, z1: 3 - k * .375, top: 'stoneTop', sx: 'riser', sy: 'retain', seed: 30 + k, grime: false });
  B({ x0: -.3, y0: 0, x1: 0, y1: 6, z0: 3, z1: 3.55, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: -.3, y0: 10.5, x1: 0, y1: 17, z0: 3, z1: 3.55, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: -16, y0: -8, x1: -9, y1: 17, z0: 3, z1: 9, top: 'roofGarden', sx: 'facade', sy: 'facade', wins: .45, lit: T.lit, vines: .4, seed: 51 });
  // back right: arcade, cornice, facade (x -9..9.5), then a parapet that opens on the upper city
  B({ x0: -9, y0: -5, x1: 9.5, y1: 0, z0: 0, z1: 2, sy: 'arcade', sx: 'plaster', seed: 60 });
  B({ x0: -9, y0: -5, x1: 9.6, y1: .18, z0: 2, z1: 2.35, top: 'stoneTop', sy: 'cornice', sx: 'cornice', grime: false });
  B({ x0: -9, y0: -5, x1: 9.5, y1: 0, z0: 2.35, z1: 9.5, top: 'roofGarden', sy: 'facade', sx: 'facade', wins: .32, lit: T.lit, vines: .45, seed: 61 });
  B({ x0: 9.5, y0: -.45, x1: 18, y1: 0, z0: 0, z1: .95, top: 'stoneTop', sy: 'plaster', sx: 'plaster', seed: 62 });
  B({ x0: 9.5, y0: -60, x1: 40, y1: -.45, z0: -30, z1: -16, top: 'roofTar', noShadow: true });
  B({ x0: 2.8, y0: 0, x1: 8.2, y1: 1.05, z0: 4.1, z1: 4.3, top: 'stoneTop', sy: 'riser', sx: 'riser', grime: false });
  B({ x0: 2.8, y0: .98, x1: 8.2, y1: 1.05, z0: 4.3, z1: 4.95, sy: 'rail', top: 'rail', grime: false, noShadow: true });
  // front right: parapet and the drop to the lower city
  B({ x0: 17.7, y0: 0, x1: 18.05, y1: 17, z0: 0, z1: .6, top: 'stoneTop', sx: 'plaster', sy: 'plaster', seed: 70 });
  for (let gx = 0; gx < 6; gx++) for (let gy = 0; gy < 9; gy++) {
    if (E3.h3(gx, gy, 81) < .25) continue; const x0 = 20 + gx * 3.6 + E3.h3(gx, gy, 82) * 1.2, y0 = -6 + gy * 3.6 + E3.h3(gx, gy, 83) * 1.2, h = -15 + E3.h3(gx, gy, 84) * 5;
    B({ x0, y0, x1: x0 + 2.2 + E3.h3(gx, gy, 85) * 1.2, y1: y0 + 2.2 + E3.h3(gx, gy, 86) * 1.2, z0: -40, z1: h, top: E3.h3(gx, gy, 87) < .4 ? 'roofGarden' : 'roofTar', sx: 'facade', sy: 'facade', wins: .4, lit: T.lit, seed: (gx * 31 + gy) | 0, vines: .3 });
  }
  // the busking stage and its piano
  B({ x0: 7, y0: .8, x1: 11.4, y1: 3.4, z0: 0, z1: .35, top: 'boards', sx: 'boards', sy: 'boards', grime: false });
  B({ x0: 8.3, y0: .9, x1: 10.1, y1: 1.5, z0: .35, z1: 1.65, top: 'lacquer', sx: 'lacquer', sy: 'pianoFront', grime: false });
  Sp({ k: 'stand', x: 8.0, y: 2.7, z: .35 }); Sp({ k: 'drum', x: 10.9, y: 1.6, z: .35 });
  if (det >= 1) { Sp({ k: 'stand', x: 10.5, y: 2.9, z: .35 }); Sp({ k: 'amp', x: 7.5, y: 1.3, z: .35 }); Sp({ k: 'caseOpen', x: 7.6, y: 4.3, z: 0 }); }
  if (det >= 2) { Sp({ k: 'chair', x: 9.3, y: 2.9, z: .35 }); Sp({ k: 'standDown', x: 6.2, y: 3.6, z: 0 }); Sp({ k: 'cup', x: 8.5, y: 4.4, z: 0 }); }
  // fig tree in a planter, back corner
  B({ x0: .6, y0: .6, x1: 4, y1: 4, z0: 0, z1: .5, top: 'soil', sx: 'stoneTop', sy: 'stoneTop', seed: 72 });
  Sp({ k: 'tree', x: 2.3, y: 2.3, z: .5, w: 92, h: 98, style: 'fig', seed: 11, dz: .3 });
  // fountain basin (water reacts to sound in the overlay)
  const PX = 1.4, PY = 9.6, PW = 4.2;
  B({ x0: PX, y0: PY, x1: PX + PW, y1: PY + .3, z0: 0, z1: .45, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: PX, y0: PY + PW - .3, x1: PX + PW, y1: PY + PW, z0: 0, z1: .45, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: PX, y0: PY + .3, x1: PX + .3, y1: PY + PW - .3, z0: 0, z1: .45, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: PX + PW - .3, y0: PY + .3, x1: PX + PW, y1: PY + PW - .3, z0: 0, z1: .45, top: 'stoneTop', sx: 'plaster', sy: 'plaster' });
  B({ x0: PX + .3, y0: PY + .3, x1: PX + PW - .3, y1: PY + PW - .3, z0: -.5, z1: .28, top: 'pool' });
  B({ x0: PX + PW / 2 - .3, y0: PY + PW / 2 - .3, x1: PX + PW / 2 + .3, y1: PY + PW / 2 + .3, z0: 0, z1: .7, top: 'stoneTop', sx: 'stoneTop', sy: 'stoneTop' });
  Sp({ k: 'horn', x: PX + PW / 2, y: PY + PW / 2, z: .7 });
  // kiosk (ticket booth with posters)
  B({ x0: 12.6, y0: 13.4, x1: 14.2, y1: 15, z0: 0, z1: 2.1, top: 'kioskTop', sx: 'timber', sy: 'poster', seed: 3 });
  B({ x0: 12.35, y0: 13.15, x1: 14.45, y1: 15.25, z0: 2.1, z1: 2.25, top: 'kioskTop', sx: 'kioskTop', sy: 'kioskTop' });
  // lamps
  const lamps = [[5.6, .7], [17.3, 3.8], [17.3, 11.2], [.8, 16.2], [-2.5, 1.2]];
  lamps.forEach(([x, y], k) => { const z = x < 0 ? 3 : 0; Sp({ k: 'lamp', x, y, z, h: 58, lit: lampOn && k !== 2 }); if (lampOn && k !== 2) lights.push({ x, y: y + .1, z: z + 3.2, c: SODIUM, i: 1.5 * T.lamps, r: 2.8 }); });
  // benches, bushes, details
  Sp({ k: 'bench', x: 15.6, y: 7.2, z: 0 }); Sp({ k: 'bench', x: 15.6, y: 14.2, z: 0 }); Sp({ k: 'bench', x: -3, y: 13.5, z: 3 });
  const bushes = [[17.2, 1.4, 14, 6], [17.2, 9, 16, 7], [6.4, .55, 12, 5], [.4, 9.8, 12, 6], [-1.2, 5, 14, 6], [-1, 11.8, 14, 6], [12.6, .5, 10, 5]];
  bushes.slice(0, det === 0 ? 3 : det === 1 ? 5 : 7).forEach(([x, y, w, h], k) => Sp({ k: 'bush', x, y, z: x < 0 ? 3 : 0, w, h, seed: 20 + k, style: k % 3 === 2 ? 'fern' : 'moss' }));
  if (det >= 1) {
    Sp({ k: 'tree', x: -4.5, y: 2.6, z: 3, w: 40, h: 46, style: 'moss', seed: 5 }); Sp({ k: 'tree', x: -4, y: 14.5, z: 3, w: 44, h: 50, style: 'fig', seed: 7 });
    for (const [x, y] of [[4.2, 1.1], [5, .95], [7.1, 1.05]]) Sp({ k: 'bush', x, y, z: 4.3, w: 9, h: 4, seed: x * 9 | 0, style: 'flowers' });
    B({ x0: 12.2, y0: 3.6, x1: 13.6, y1: 4.7, z0: -.01, z1: .005, top: 'chalk', noShadow: true });
    wires.push({ pts: [[0, .1, 4.6], [5.6, .75, 3.4]], sag: .3, c: 'tw1', bulbs: lampOn ? [.2, .4, .6, .8] : [] });
    wires.push({ pts: [[9.4, .1, 6.5], [17.3, 3.9, 3.4]], sag: .7, c: 'tw1', bulbs: lampOn ? [.15, .3, .45, .6, .75, .9] : [] });
    [[6, 6.2], [9.8, 5.1], [3.4, 8.5]].forEach(([x, y], k) => Sp({ k: k % 2 ? 'sheet2' : 'sheet', x, y, z: 0, dz: -.2 }));
  }
  if (det >= 2) {
    B({ x0: 13.2, y0: 0, x1: 15.2, y1: .05, z0: 2.8, z1: 4.8, sy: 'poster', seed: 2 });
    wires.push({ pts: [[-9, 4, 7.5], [4, .1, 8.2]], sag: 1.1, c: 'tw0' }); wires.push({ pts: [[-9, 9, 6.8], [-.2, .1, 7]], sag: 1.4, c: 'tw0' });
    [[11.8, 9.5], [7.4, 13.6], [14.8, 9.9], [1.4, 6.3], [12.5, 2.2]].forEach(([x, y], k) => Sp({ k: ['sheet', 'cassette', 'sheet2', 'sheet', 'cassette'][k], x, y, z: 0, dz: -.2 }));
    [[13.1, 8.4], [13.5, 8.7], [6.9, 15.1]].forEach(([x, y]) => Sp({ k: 'bird', x, y, z: 0 }));
    Sp({ k: 'crate', x: 14.9, y: 12.6, z: 0 }); Sp({ k: 'crate', x: 15.1, y: 12.9, z: .22 });
    for (const [x, y] of [[8.8, 15.8], [11, 16.4], [1.2, 8.4], [16.6, 16]]) Sp({ k: 'bush', x, y, z: 0, w: 8, h: 4, seed: (x * 7) | 0, style: 'fern' });
  }
  return { W: 480, H: 270, a: 16, b: 9.6, c: 18.1, ox: 216, oy: 30, tpm: 8, spx: 1, wpx: 1, boxes: boxes.filter(b => b.top || b.sx || b.sy), sprites, wires, lights,
    sun: { dir: T.sun }, pool: { x0: 1.7, y0: 9.9, x1: 5.3, y1: 13.5, z: .28 }, piano: { x: 9.2, y: 1.8, z: 1.2 } };
}

// far city beyond the open parapet: three stepped layers rising to the peak and its amphitheater
function farCity(S, keys, lit, night) {
  const W = S.W, H = S.H, ID = E3.ID, peak = 430, prof = [];
  const layers = [{ top: 26, slope: .55, base: 170, step: 9, k: keys[0], seed: 3 }, { top: 58, slope: .62, base: 190, step: 12, k: keys[1], seed: 5 }, { top: 92, slope: .7, base: 230, step: 15, k: keys[2], seed: 8 }];
  for (const Ly of layers) { const p = new Int16Array(W); for (let x = 0; x < W; x++) { const cell = Math.floor(x / Ly.step); const cx = cell * Ly.step + Ly.step / 2; let y = Ly.top + Math.abs(cx - peak) * Ly.slope; y += Math.round((E3.h3(cell, 1, Ly.seed) - .5) * 10); p[x] = Math.round(y); } prof.push(p); }
  return (px, py, bd) => {
    let hit = -1;
    for (let l = layers.length - 1; l >= 0; l--) if (py >= prof[l][px]) { hit = l; break; }
    if (hit < 0) return -1;
    const Ly = layers[hit];
    // the amphitheater bowl on the crown of the far layer
    if (hit === 0) { const dx = (px - peak) / 22, dy = (py - (Ly.top - 2)) / 7; const r = dx * dx + dy * dy; if (r < 1 && dy > -.2) { const ring = Math.floor(Math.sqrt(r) * 4); return ring % 2 ? E3.SH[ID[keys[0]]] : E3.LT[ID[keys[0]]]; } }
    if (night && hit > 0 && (px % 3 === 1) && (py % 4 === 2) && E3.h3(px, py, 17 + hit) < lit * .55) return ID.br5;
    // a thin mist band at each layer's foot
    const foot = Math.min(H, Ly.base); if (py > foot - 14 && bd > .35 + (foot - py) / 28) return E3.LT[ID[Ly.k]];
    return ID[Ly.k];
  };
}

// fog for one look + time + weather: thin haze toward the back of the room, more with height loss (the lower city)
function fogFor(T, Wt, RGBF, ID) { return { c: RGBF[ID[T.fogKey]].slice(), a: -.3 + (Wt.fogA || 0), z: -.6, kz: .06, d0: 34, kd: .012 * (Wt.fogKd || 1), max: .85 }; }
root.fogFor = fogFor;
root.LOOKS = LOOKS; root.TIMES = TIMES; root.WEATHERS = WEATHERS; root.buildRoom = room; root.farCity = farCity;
})(typeof window !== 'undefined' ? window : globalThis);
