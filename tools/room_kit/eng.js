// Look-study renderer. A trimmed copy of the lookbook engine (docs/art-direction/mock/lookbook-engine.js):
// boxes and pixel sprites on the game's projection, ray-traced sun shadows, box AO, point lights, and the
// palette-ramp lighting with Bayer dither. Split in two passes so a look can be swapped without re-tracing:
//   geom(S)            -> albedo ids, depth, normals, shadow, occlusion (depends on room, detail, sun)
//   shade(G, S, L, E)  -> pixels (depends on the look's palette + shading settings and the environment)
(function (root) {
'use strict';
const RAMPS = [['tw', 8], ['br', 7], ['mo', 6], ['co', 6], ['ru', 3], ['le', 5], ['bl', 5], ['pa', 4], ['pe', 4]];
const KEYS = []; for (const [r, n] of RAMPS) for (let i = 0; i < n; i++) KEYS.push(r + i);
KEYS.push('ne0', 'ne1', 'wr0', 'wr1');
const ID = {}; KEYS.forEach((k, i) => ID[k] = i);
const NONE = 255;
const SH = new Uint8Array(256), LT = new Uint8Array(256), EMI = new Uint8Array(256);
for (let i = 0; i < 256; i++) { SH[i] = i; LT[i] = i; }
for (const [r, n] of RAMPS) for (let i = 0; i < n; i++) { SH[ID[r + i]] = ID[r + Math.max(0, i - 1)]; LT[ID[r + i]] = ID[r + Math.min(n - 1, i + 1)]; }
SH[ID.br0] = ID.tw0; SH[ID.mo0] = ID.tw0; SH[ID.co0] = ID.tw0; SH[ID.ru0] = ID.tw1; SH[ID.ne0] = ID.tw4; SH[ID.ne1] = ID.mo3;
LT[ID.ne0] = ID.tw7; LT[ID.ne1] = ID.mo5; LT[ID.ru2] = ID.br4; LT[ID.co5] = ID.tw7; LT[ID.mo5] = ID.br6; LT[ID.tw7] = ID.bl4; LT[ID.co0] = ID.co1;
SH[ID.le0] = ID.mo3; SH[ID.bl0] = ID.tw4; SH[ID.pa0] = ID.tw4; SH[ID.pe0] = ID.ru2; LT[ID.le4] = ID.pe3; LT[ID.pe3] = ID.bl4;
['ne0', 'ne1', 'br6', 'wr0', 'wr1'].forEach(k => EMI[ID[k]] = 1);
const hexF = h => { const n = parseInt(h.slice(1), 16); return [(n >> 16) / 255, ((n >> 8) & 255) / 255, (n & 255) / 255]; };
const RGBF = KEYS.map(() => [0, 0, 0]);
function setPalette(map) { KEYS.forEach((k, i) => { RGBF[i] = hexF(map[k]); }); }
const BAY = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5].map(v => (v + .5) / 16);
const bay = (x, y) => BAY[((y & 3) << 2) | (x & 3)];
function h3(a, b, c) { let h = Math.imul(a | 0, 374761393) ^ Math.imul(b | 0, 668265263) ^ Math.imul((c | 0) + 1, 1274126177); h = Math.imul(h ^ (h >>> 13), 1103515245); h ^= h >>> 16; return (h >>> 0) / 4294967296; }
function vn(x, y, s) { const xi = Math.floor(x), yi = Math.floor(y), xf = x - xi, yf = y - yi, a = h3(xi, yi, s), b = h3(xi + 1, yi, s), c = h3(xi, yi + 1, s), d = h3(xi + 1, yi + 1, s), u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf); return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v; }
const clamp = (v, a, b) => v < a ? a : v > b ? b : v;

// ---------- tiles: 16x16 palette ids, 4 variants; DET = detail level 0..2 ----------
let DET = 1, TILES = {};
function mk(fn, n = 4) {
  const out = [];
  for (let s = 0; s < n; s++) {
    const t = new Uint8Array(256).fill(NONE);
    const T = { s, set(x, y, k) { if (x >= 0 && x < 16 && y >= 0 && y < 16) t[y * 16 + x] = typeof k === 'string' ? ID[k] : k; }, get(x, y) { return t[y * 16 + x]; },
      fill(k) { t.fill(ID[k]); }, rect(x, y, w, h, k) { for (let j = y; j < y + h; j++) for (let i = x; i < x + w; i++) this.set(i, j, k); },
      r(x, y) { return h3(x, y, s * 977 + 13); }, each(f) { for (let y = 0; y < 16; y++) for (let x = 0; x < 16; x++) f(x, y); } };
    fn(T, s); out.push(t);
  }
  return out;
}
// smooth plaster: plain at low detail; water streaks from the top, then speckles and a crack as detail rises
function plaster(t, s, base, dark, light) {
  t.fill(base);
  if (DET >= 1) for (let k = 0; k < (DET >= 2 ? 3 : 2); k++) { if (t.r(k, 40) < .5) continue; const x = (t.r(k, 41) * 16) | 0, L = 3 + ((t.r(k, 42) * (DET >= 2 ? 13 : 7)) | 0); for (let y = 0; y < L; y++) if (t.r(x, y + 50) < .85) t.set(x, y, dark); }
  if (DET >= 2) { t.each((x, y) => { const r = t.r(x, y); if (r < .025) t.set(x, y, dark); else if (r > .988) t.set(x, y, light); });
    if (s === 1) { let x = 4 + ((t.r(3, 3) * 8) | 0); for (let y = 4; y < 13; y++) { t.set(x, y, dark); if (t.r(y, x) < .35) x += t.r(x, y) < .5 ? -1 : 1; } } }
}
function buildTiles(det) {
  DET = det;
  const P = (b, d, l) => (t, s) => plaster(t, s, b, d, l);
  TILES = {
    plaster: mk(P('co3', 'co2', 'co4')),
    plasterDark: mk(P('co2', 'co1', 'co3')),
    plasterWarm: mk(P('pe1', 'pe0', 'pe2')),
    win: mk((t, s) => { plaster(t, s, 'co3', 'co2', 'co4'); t.rect(4, 2, 8, 11, 'co1'); t.rect(5, 3, 6, 9, 'tw1'); t.rect(5, 3, 6, 1, 'tw2'); t.rect(3, 13, 10, 1, 'co4');
      if (DET >= 1 && s % 2) { t.set(5, 12, 'mo3'); t.set(6, 12, 'mo4'); t.set(7, 12, 'mo3'); }
      if (DET >= 2 && s === 2) for (let y = 3; y < 11; y += 2) t.rect(5, y, 6, 1, 'tw2'); }),
    winLit: mk((t, s) => { plaster(t, s, 'co3', 'co2', 'co4'); t.rect(4, 2, 8, 11, 'co1'); t.rect(5, 3, 6, 9, 'br4'); t.rect(5, 3, 6, 3, 'br6'); t.rect(3, 13, 10, 1, 'co4'); if (s % 2) t.rect(7, 3, 1, 9, 'br3'); }, 2),
    arcade: mk((t, s) => { t.fill('co3');
      t.each((x, y) => { const open = x >= 3 && x <= 12 && (y >= 6 || (x - 7.5) ** 2 + ((y - 6) * 1.25) ** 2 <= 4.9 ** 2);
        if (open) t.set(x, y, y < 5 ? 'tw0' : y < 11 ? 'tw1' : 'tw2'); });
      t.each((x, y) => { if (t.get(x, y) !== ID.co3) return; const nb = [[1, 0], [-1, 0], [0, 1]].some(([dx, dy]) => { const v = t.get(clamp(x + dx, 0, 15), clamp(y + dy, 0, 15)); return v === ID.tw0 || v === ID.tw1 || v === ID.tw2; }); if (nb) t.set(x, y, 'co2'); });
      t.set(7, 0, 'co4'); t.set(8, 0, 'co4'); t.rect(0, 15, 3, 1, 'co2'); t.rect(13, 15, 3, 1, 'co2');
      if (DET >= 1 && s % 2) { t.set(1, 14, 'mo3'); t.set(2, 14, 'mo4'); t.set(14, 13, 'mo3'); }
      if (DET >= 2 && s === 0) { t.set(9, 13, 'br3'); t.set(10, 13, 'br2'); } }),
    cornice: mk((t, s) => { t.fill('co3'); t.rect(0, 0, 16, 2, 'co4'); t.rect(0, 2, 16, 1, 'co2'); if (DET >= 1) t.each((x, y) => { if (y > 2 && t.r(x, y) < .08) t.set(x, y, 'co2'); }); }),
    paving: mk((t, s) => { t.each((x, y) => { const seam = y % 8 === 7 || ((x + (y >> 3) * 8) % 16 === 15); let k = seam ? 'co2' : (DET >= 2 && h3(x >> 3, y >> 3, s + 3) < .1 ? 'co4' : 'co3');
        if (!seam && DET >= 2 && t.r(x, y) < .025) k = 'co2';
        if (DET >= 1) { const m = vn(x / 5 + s * 4, y / 5, s + 31); if (seam && m > (DET >= 2 ? .63 : .68)) k = m > .78 ? 'mo4' : 'mo3'; else if (DET >= 2 && m > .9) k = 'mo3'; }
        t.set(x, y, k); }); }),
    stoneTop: mk((t, s) => { t.fill('co4'); t.each((x, y) => { if (DET >= 1 && t.r(x, y) < .1) t.set(x, y, 'co3'); if (DET >= 2 && vn(x / 4, y / 4, s + 9) > .72) t.set(x, y, 'mo4'); }); }),
    riser: mk((t, s) => { t.fill('co2'); t.rect(0, 0, 16, 1, 'co3'); if (DET >= 1) t.each((x, y) => { if (t.r(x, y) < .06) t.set(x, y, 'co1'); }); }),
    retain: mk((t, s) => { t.fill('co2'); t.each((x, y) => { if (y === 15) t.set(x, y, 'co1'); }); if (DET >= 1) for (const x of [5]) { if (t.r(x, 1) < .55) continue; for (let y = 1; y < 12; y++) if (t.r(x, y) < .75) t.set(x, y, 'co1'); }
      if (DET >= 2) t.each((x, y) => { const m = vn(x / 4 + s * 3, y / 4, s + 2); if (m > .78) t.set(x, y, m > .85 ? 'mo3' : 'mo2'); }); }),
    mosaic: mk((t, s) => { t.each((x, y) => { const d = Math.max(Math.abs(x - 7.5), Math.abs(y - 7.5)); t.set(x, y, d > 6.5 ? 'co2' : (Math.floor(d) % 3 === 0 ? 'co4' : 'co3')); }); }, 1),
    timber: mk((t, s) => { t.each((x, y) => { let k = x % 4 === 0 ? 'br1' : 'br2'; if (x % 4 === 1 && t.r(x, y) < .4) k = 'br3'; if (DET >= 1 && x % 4 !== 0 && t.r(x, y) < .1) k = 'br1'; t.set(x, y, k); }); }),
    brass: mk((t, s) => { t.fill('br4'); t.rect(0, 0, 16, 1, 'br5'); t.rect(0, 15, 16, 1, 'br3'); t.each((x, y) => { if (t.r(x, y) < .05) t.set(x, y, 'br3'); if (DET >= 2 && vn(x / 3, y / 3, s) > .72) t.set(x, y, 'mo4'); }); }, 2),
    lacquer: mk((t, s) => { t.fill('tw1'); t.each((x, y) => { if ((x + y) % 11 === 0) t.set(x, y, 'tw3'); else if (t.r(x, y) < .05) t.set(x, y, 'tw2'); }); }, 1),
    pianoFront: mk((t, s) => { t.fill('tw1'); t.rect(0, 6, 16, 4, 'co5'); for (let x = 3; x < 16; x += 4) t.rect(x, 6, 1, 4, 'co3'); for (const x of [1, 2, 5, 6, 9, 10, 13]) t.rect(x, 6, 1, 2, 'tw0'); t.rect(0, 10, 16, 1, 'tw0'); t.rect(2, 1, 12, 3, 'tw2'); t.set(8, 2, 'br4'); }, 1),
    mossTop: mk((t, s) => { t.fill('mo2'); t.each((x, y) => { const r = t.r(x, y); if (r < .22) t.set(x, y, 'mo1'); else if (r > .84) t.set(x, y, 'mo3'); if (DET >= 1 && r > .975) t.set(x, y, 'mo4'); }); }),
    soil: mk((t, s) => { t.fill('mo1'); t.each((x, y) => { const r = t.r(x, y); if (r < .25) t.set(x, y, 'br0'); else if (r > .85) t.set(x, y, 'mo2'); if (vn(x / 3, y / 3, s) > .62) t.set(x, y, r < .5 ? 'mo2' : 'mo3'); }); }),
    boards: mk((t, s) => { t.each((x, y) => { let k = x % 4 === 0 ? 'co1' : 'co2'; if (x % 4 === 1 && t.r(x, y) < .35) k = 'co3'; if (DET >= 1 && x % 4 !== 0 && t.r(x, y) < .08) k = 'br1'; t.set(x, y, k); }); }),
    pool: mk((t, s) => { t.fill('mo2'); t.each((x, y) => { if (Math.sin(x * .7 + y * 1.9 + s * 2) > .88) t.set(x, y, 'mo3'); else if (t.r(x, y) < .04) t.set(x, y, 'pa0'); }); }),
    roofTar: mk((t, s) => { t.fill('co1'); t.each((x, y) => { const r = t.r(x, y); if (r < .2) t.set(x, y, 'co2'); if (vn(x / 4, y / 4, s + 2) > .66) t.set(x, y, 'mo2'); }); t.rect(0, 15, 16, 1, 'co0'); }),
    roofGarden: mk((t, s) => { t.fill('mo2'); t.each((x, y) => { const n = vn(x / 3 + s * 5, y / 3, s + 4); if (n > .62) t.set(x, y, n > .74 ? 'le1' : 'le0'); else if (n < .3) t.set(x, y, 'co1'); }); }),
    poster: mk((t, s) => { plaster(t, s, 'co3', 'co2', 'co4'); t.rect(1, 1, 14, 14, 'co4'); t.rect(2, 2, 12, 12, s % 2 ? 'bl1' : 'pe1'); t.rect(2, 2, 12, 4, s % 2 ? 'bl0' : 'pe0');
      for (const y of [8, 9.5, 11].map(Math.round)) t.rect(3, y, 10, 1, 'co5'); t.rect(5, 7, 2, 2, 'tw2'); t.rect(9, 9, 2, 2, 'tw2'); t.rect(6, 4, 1, 1, 'co5'); t.rect(8, 3, 3, 1, 'co5');
      if (DET >= 1) t.each((x, y) => { if (y > 9 && t.r(x, y) < .3) t.set(x, y, 'co3'); }); }, 2),
    chalk: mk((t, s) => { t.fill('co3'); for (const y of [4, 6, 8, 10, 12]) t.rect(1, y, 14, 1, 'co5'); t.rect(4, 7, 2, 2, 'co5'); t.rect(5, 3, 1, 5, 'co5'); t.rect(10, 9, 2, 2, 'co5'); t.rect(11, 5, 1, 5, 'co5'); }, 1),
    kioskTop: mk((t, s) => { t.fill('ru1'); t.each((x, y) => { if (y % 4 === 0) t.set(x, y, 'ru0'); if (DET >= 2 && vn(x / 3, y / 3, s) > .7) t.set(x, y, 'mo3'); }); }),
    rail: mk((t, s) => { t.fill('co1'); t.rect(0, 0, 16, 2, 'co3'); }, 1),
    winWarm: mk((t, s) => { plaster(t, s, 'pe1', 'pe0', 'pe2'); t.rect(4, 2, 8, 11, 'ru1'); t.rect(5, 3, 6, 9, 'tw1'); t.rect(5, 3, 6, 1, 'tw2'); t.rect(3, 13, 10, 1, 'pe2'); if (DET >= 1 && s % 2) { t.set(5, 12, 'le1'); t.set(6, 12, 'bl2'); t.set(7, 12, 'le1'); } }),
    winWarmLit: mk((t, s) => { plaster(t, s, 'pe1', 'pe0', 'pe2'); t.rect(4, 2, 8, 11, 'ru1'); t.rect(5, 3, 6, 9, 'br4'); t.rect(5, 3, 6, 3, 'br6'); t.rect(3, 13, 10, 1, 'pe2'); }, 2),
    brick: mk((t, s) => { t.each((x, y) => { const row = y >> 2, off = row % 2 ? 4 : 0, mort = y % 4 === 3 || ((x + off) % 8) === 7; let k = mort ? 'co2' : (h3((x + off) >> 3, row, s) < .25 ? 'ru2' : 'ru1'); if (!mort && DET >= 2 && t.r(x, y) < .06) k = 'ru0'; t.set(x, y, k); }); }),
    winBrick: mk((t, s) => { t.each((x, y) => { const row = y >> 2, off = row % 2 ? 4 : 0, mort = y % 4 === 3 || ((x + off) % 8) === 7; t.set(x, y, mort ? 'co2' : 'ru1'); }); t.rect(4, 2, 8, 11, 'co1'); t.rect(5, 3, 6, 9, 'tw1'); t.rect(4, 13, 8, 1, 'co4'); t.rect(4, 1, 8, 1, 'co3'); }),
    marble: mk((t, s) => { t.fill('tw6'); t.each((x, y) => { const v = Math.sin(x * .5 + y * .9 + vn(x / 4, y / 4, s + 5) * 5); if (DET >= 1 && v > .95) t.set(x, y, 'tw5'); else if (v < -.97) t.set(x, y, 'tw7'); }); }),
    winMarble: mk((t, s) => { t.fill('tw6'); t.rect(5, 1, 6, 13, 'tw4'); t.rect(6, 2, 4, 11, 'tw1'); t.set(6, 2, 'tw4'); t.set(9, 2, 'tw4'); t.rect(4, 14, 8, 1, 'tw7'); t.rect(7, 2, 2, 11, 'tw2'); }),
    winMarbleLit: mk((t, s) => { t.fill('tw6'); t.rect(5, 1, 6, 13, 'tw4'); t.rect(6, 2, 4, 11, 'br4'); t.rect(6, 2, 4, 3, 'br6'); t.rect(4, 14, 8, 1, 'tw7'); }, 2),
    marbleTile: mk((t, s) => { t.each((x, y) => { const seam = x % 8 === 7 || y % 8 === 7; let k = seam ? 'tw4' : ((x >> 3) + (y >> 3)) % 2 ? 'tw5' : 'tw6'; if (!seam && DET >= 2 && t.r(x, y) < .02) k = 'tw4'; t.set(x, y, k); }); }),
    column: mk((t, s) => { t.each((x, y) => t.set(x, y, x % 4 === 0 ? 'tw5' : x % 4 === 2 ? 'tw7' : 'tw6')); }, 1),
    lawn: mk((t, s) => { t.fill('le1'); t.each((x, y) => { const r = t.r(x, y); if (r < .16) t.set(x, y, 'le0'); else if (r > .9) t.set(x, y, 'le2'); if (DET >= 2 && r > .993) t.set(x, y, ['bl3', 'pe3', 'tw7'][(x + y) % 3]); }); }),
    gravel: mk((t, s) => { t.fill('co4'); t.each((x, y) => { const r = t.r(x, y); if (r < .08) t.set(x, y, 'co3'); else if (r > .96) t.set(x, y, 'co5'); if (DET >= 1 && vn(x / 4, y / 4, s + 3) > .8) t.set(x, y, 'le0'); }); }),
    hedge: mk((t, s) => { t.fill('le0'); t.each((x, y) => { const r = t.r(x, y); if (r < .3) t.set(x, y, 'mo3'); else if (r > .8) t.set(x, y, 'le1'); }); }),
    flowerbed: mk((t, s) => { t.fill('le0'); t.each((x, y) => { const r = t.r(x, y); if (r < .35) t.set(x, y, 'le1'); if (r > .82) t.set(x, y, ['bl2', 'bl3', 'pe2', 'pa2', 'pa1'][(x * 7 + y * 3 + s) % 5]); }); }),
    tarp: mk((t, s) => { const pair = [['ru1', 'ru2'], ['pe0', 'pe1'], ['mo3', 'mo4'], ['bl0', 'bl1']][s]; t.each((x, y) => { let k = pair[(x >> 2) & 1]; if (y === 15) k = 'tw2'; t.set(x, y, k); }); }),
    road: mk((t, s) => { t.fill('co1'); t.each((x, y) => { if (t.r(x, y) < .06) t.set(x, y, 'co2'); }); if (s % 2 === 0) t.rect(7, 2, 2, 6, 'co4'); }),
    staveStone: mk((t, s) => { t.fill('co3'); for (const y of [4, 6, 8, 10, 12]) t.rect(0, y, 16, 1, 'co2'); if (s === 0) { t.rect(3, 9, 2, 2, 'ne1'); t.rect(4, 4, 1, 6, 'co1'); t.rect(9, 6, 2, 2, 'ne1'); t.rect(10, 2, 1, 5, 'co1'); } else { t.rect(6, 7, 2, 2, 'ne1'); t.rect(7, 3, 1, 5, 'co1'); t.rect(12, 11, 2, 2, 'ne1'); } }, 2),
    records: mk((t, s) => { t.fill('br1'); for (let y = 1; y < 16; y += 5) { t.rect(0, y + 3, 16, 1, 'br0'); for (let x = 0; x < 16; x++) t.set(x, y + (x % 3 === 0 ? 1 : 0), ['bl1', 'pa1', 'pe1', 'le1', 'tw5', 'ru2'][(x * 5 + y + s) % 6]); for (let x = 0; x < 16; x++) for (let k = 1; k < 3; k++) t.set(x, y + k, ['bl0', 'pa0', 'pe0', 'le0', 'tw4', 'ru1'][(x * 5 + y + s) % 6]); } }),
    modules: mk((t, s) => { t.fill('br1'); t.rect(0, 0, 16, 1, 'br2'); for (let j = 0; j < 3; j++) for (let i = 0; i < 3; i++) { const x = 1 + i * 5, y = 2 + j * 5; t.rect(x, y, 4, 4, 'tw1'); t.rect(x, y, 4, 1, 'co2'); t.set(x + 1, y + 2, ['ne1', 'ne0', 'br5', 'ne1'][(i + j + s) % 4]); } }, 2),
    speaker: mk((t, s) => { t.fill('tw1'); t.rect(0, 0, 16, 1, 'co1'); for (const [cx, cy, r] of [[8, 5, 3], [8, 11, 2]]) t.each((x, y) => { const d = Math.hypot(x - cx, y - cy); if (d < r + .5) t.set(x, y, d < 1 ? 'co3' : d < r - .5 ? 'co0' : 'co2'); }); }, 1),
    shutter: mk((t, s) => { t.fill('co2'); t.rect(1, 3, 14, 13, 'ru1'); for (let y = 4; y < 16; y += 2) t.rect(1, y, 14, 1, 'ru0'); t.rect(0, 1, 16, 2, s % 2 ? 'bl0' : 'mo3'); if (DET >= 1) { t.rect(3, 1, 6, 1, 'co4'); t.set(12, 9, 'tw1'); } if (DET >= 2 && s === 2) for (let x = 2; x < 9; x++) t.set(x, 7 + (x % 3), 'pe2'); }),
    // shopfront doors are never a way in: boarded across, a little rubble at the foot (real doorways are open gaps)
    shopDoor: mk((t, s) => { t.fill('co3'); t.rect(0, 1, 16, 2, s % 2 ? 'ru2' : 'pa0'); t.rect(2, 1, 8, 1, 'co5'); t.rect(2, 5, 5, 11, 'br1'); t.rect(3, 6, 3, 4, 'tw1'); t.set(6, 11, 'br4'); t.rect(9, 5, 6, 7, 'co1'); t.rect(10, 6, 4, 5, s === 3 ? 'br4' : 'tw2'); t.rect(9, 12, 6, 1, 'co4');
      const plank = (y0, y1) => { for (let x = 1; x <= 7; x++) { const y = Math.round(y0 + (y1 - y0) * (x - 1) / 6); t.set(x, y, 'br4'); t.set(x, y + 1, 'br3'); } t.set(1, y0, 'co1'); t.set(7, y1, 'co1'); };
      plank(7, 7); if (s % 2) plank(13, 10); else plank(10, 13); if (s >= 2) plank(s === 2 ? 4 : 12, s === 2 ? 5 : 12);
      for (let x = 0; x < 9; x++) { const r = t.r(x, 60); if (r < .7) t.set(x, 15, r < .25 ? 'co4' : r < .5 ? 'co2' : 'co3'); if (x > 0 && x < 8 && t.r(x, 61) < .3) t.set(x, 14, t.r(x, 62) < .5 ? 'co4' : 'co2'); } }),
    shopWin: mk((t, s) => { t.fill('co3'); t.rect(0, 1, 16, 2, ['bl0', 'pe0', 'mo3', 'pa0'][s]); t.rect(1, 4, 14, 9, 'co1'); t.rect(2, 5, 12, 7, 'tw1'); for (let i = 0; i < 5; i++) t.set(3 + i, 10 - i, 'tw3'); if (s === 1) { t.rect(4, 8, 2, 4, 'br3'); t.rect(8, 7, 3, 5, 'br2'); t.rect(12, 9, 1, 3, 'br4'); } t.rect(0, 13, 16, 3, 'co2'); }),
    worn: mk((t, s) => { t.fill('co4'); t.each((x, y) => { const r = t.r(x, y); if (r < .18) t.set(x, y, 'co3'); else if (r > .97) t.set(x, y, 'co5'); }); }),
    pipeWall: mk((t, s) => { t.fill('co2'); t.rect(6, 0, 2, 16, 'co3'); t.rect(7, 0, 1, 16, 'co4'); t.rect(5, 4, 4, 1, 'co1'); t.rect(5, 12, 4, 1, 'co1'); if (DET >= 1) t.each((x, y) => { if (x > 8 && vn(x / 3, y / 3, s) > .72) t.set(x, y, 'mo2'); }); }),
    niche: mk((t, s) => { t.fill('co2'); t.each((x, y) => { const open = x >= 4 && x <= 11 && (y >= 6 || (x - 7.5) ** 2 + ((y - 6) * 1.3) ** 2 <= 3.6 ** 2) && y <= 14; if (open) t.set(x, y, y < 8 ? 'tw0' : 'tw1'); }); t.rect(3, 15, 10, 1, 'co3'); if (s % 2) { t.rect(6, 11, 4, 3, 'br3'); t.rect(7, 10, 2, 1, 'br5'); } }),
    plaque: mk((t, s) => { t.fill('co2'); t.rect(3, 4, 10, 8, 'br2'); t.rect(4, 5, 8, 6, 'br3'); for (const y of [6, 7, 8, 9, 10]) t.rect(4, y, 8, 1, y % 2 ? 'br3' : 'br4'); t.rect(6, 7, 1, 2, 'br1'); t.rect(9, 8, 1, 2, 'br1'); }, 2),
    foam: mk((t, s) => { t.each((x, y) => { const c = ((x >> 2) + (y >> 2)) % 2; t.set(x, y, c ? ((x + y) % 2 ? 'tw2' : 'tw3') : ((y % 2) ? 'tw2' : 'tw3')); }); }),
    glass: mk((t, s) => { t.fill('pa1'); t.each((x, y) => { if ((x - y + 16) % 16 < 2) t.set(x, y, 'pa2'); else if (t.r(x, y) < .04) t.set(x, y, 'pa0'); }); t.rect(0, 0, 16, 1, 'co4'); t.rect(0, 0, 1, 16, 'co4'); t.rect(8, 0, 1, 16, 'co3'); t.rect(0, 8, 16, 1, 'co3'); if (DET >= 1) t.each((x, y) => { if (y > 10 && vn(x / 3, y / 2, s) > .6) t.set(x, y, 'le1'); }); }, 2),
    tramSide: mk((t, s) => { t.fill('pe1'); t.rect(0, 0, 16, 2, 'co3'); t.rect(0, 3, 16, 6, 'co1'); for (let x = 1; x < 16; x += 5) t.rect(x, 4, 4, 4, s % 2 ? 'tw1' : 'tw2'); t.rect(0, 10, 16, 1, 'ru1'); t.rect(0, 13, 16, 3, 'co2'); if (DET >= 1) t.each((x, y) => { if (y > 10 && vn(x / 3, y / 3, s) > .66) t.set(x, y, 'ru0'); if (y < 3 && vn(x / 3, y, s + 4) > .7) t.set(x, y, 'mo3'); }); }),
    rails: mk((t, s) => { t.fill('co2'); for (const y of [3, 12]) t.rect(0, y, 16, 1, 'co4'); for (let x = 1; x < 16; x += 4) t.rect(x, 2, 2, 12, 'br1'); for (const y of [3, 12]) t.rect(0, y, 16, 1, 'co4'); }),
    clock: mk((t, s) => { t.fill('co3'); t.each((x, y) => { const d = Math.hypot(x - 7.5, y - 7.5); if (d < 6.5) t.set(x, y, d > 5.5 ? 'br3' : 'pe3'); }); t.rect(7, 3, 1, 5, 'tw1'); t.rect(7, 7, 4, 1, 'tw1'); }, 1),
    foam: mk((t, s) => { t.each((x, y) => { const c = ((x >> 2) + (y >> 2)) % 2; t.set(x, y, c ? ((x + y) % 2 ? 'tw2' : 'tw3') : ((y % 2) ? 'tw2' : 'tw3')); }); }),
    glass: mk((t, s) => { t.fill('pa1'); t.each((x, y) => { if ((x - y + 16) % 16 < 2) t.set(x, y, 'pa2'); else if (t.r(x, y) < .04) t.set(x, y, 'pa0'); }); t.rect(0, 0, 16, 1, 'co4'); t.rect(0, 0, 1, 16, 'co4'); t.rect(8, 0, 1, 16, 'co3'); t.rect(0, 8, 16, 1, 'co3'); if (DET >= 1) t.each((x, y) => { if (y > 10 && vn(x / 3, y / 2, s) > .6) t.set(x, y, 'le1'); }); }, 2),
    tramSide: mk((t, s) => { t.fill('pe1'); t.rect(0, 0, 16, 2, 'co3'); t.rect(0, 3, 16, 6, 'co1'); for (let x = 1; x < 16; x += 5) t.rect(x, 4, 4, 4, s % 2 ? 'tw1' : 'tw2'); t.rect(0, 10, 16, 1, 'ru1'); t.rect(0, 13, 16, 3, 'co2'); if (DET >= 1) t.each((x, y) => { if (y > 10 && vn(x / 3, y / 3, s) > .66) t.set(x, y, 'ru0'); if (y < 3 && vn(x / 3, y, s + 4) > .7) t.set(x, y, 'mo3'); }); }),
    clock: mk((t, s) => { t.fill('co3'); t.each((x, y) => { const d = Math.hypot(x - 7.5, y - 7.5); if (d < 6.5) t.set(x, y, d > 5.5 ? 'br3' : 'pe3'); }); t.rect(7, 3, 1, 5, 'tw1'); t.rect(7, 7, 4, 1, 'tw1'); }, 1),
    winIn: mk((t, s) => { t.fill('pe1'); t.rect(3, 1, 10, 14, 'br1'); t.rect(4, 2, 8, 12, 'pa2'); t.rect(4, 2, 8, 2, 'pa3'); t.rect(7, 2, 2, 12, 'br1'); t.rect(4, 8, 8, 1, 'br1'); t.rect(2, 15, 12, 1, 'pe2'); if (DET >= 1 && s % 2) { t.set(5, 13, 'le1'); t.set(6, 13, 'le2'); } }),
    panel: mk((t, s) => { t.fill('br2'); t.each((x, y) => { if (x % 8 === 0 || y === 0 || y === 9) t.set(x, y, 'br1'); else if (y < 9 && (x % 8 === 1 || y === 1)) t.set(x, y, 'br3'); }); t.rect(0, 10, 16, 6, 'pe1'); if (s === 1) { t.rect(3, 11, 4, 3, 'bl1'); t.rect(4, 12, 2, 1, 'pe3'); } if (s === 2) { t.rect(9, 11, 5, 4, 'tw1'); t.rect(10, 12, 3, 2, 'br4'); } }),
    guitars: mk((t, s) => { t.fill('pe1'); for (const gx of [2, 7, 12]) { t.rect(gx, 1, 1, 7, 'br1'); t.rect(gx - 1, 8, 3, 4, ['ru2', 'br3', 'tw2'][(gx + s) % 3]); t.rect(gx - 1, 9, 3, 1, 'tw1'); t.set(gx, 10, 'tw0'); } t.rect(0, 14, 16, 2, 'br1'); }),
    board: mk((t, s) => { t.fill('tw0'); t.rect(0, 0, 16, 1, 'co2'); t.rect(0, 15, 16, 1, 'co2'); for (let y = 3; y < 14; y += 3) for (let x = 1; x < 15; x++) if (h3(x, y, s) < .6) t.set(x, y, x < 6 ? 'br5' : 'br4'); }, 2),
    wainscot: mk((t, s) => { t.fill('pe1'); t.each((x, y) => { if (y >= 9) t.set(x, y, y === 9 ? 'br3' : y === 15 ? 'br0' : (x % 8 === 0 ? 'br1' : 'br2')); else if (DET >= 2 && t.r(x, y) < .03) t.set(x, y, 'pe0'); });
      if (s === 1) { t.rect(4, 2, 7, 5, 'br1'); t.rect(5, 3, 5, 3, ['pa1', 'le1', 'pe2', 'bl1'][(s * 3) % 4]); } if (s === 2) { t.rect(7, 3, 2, 2, 'br5'); t.set(7, 5, 'br3'); } }),
    shelvesWall: mk((t, s) => { t.fill('br1'); for (const y of [0, 5, 10, 15]) t.rect(0, y, 16, 1, 'br2'); t.each((x, y) => { if (y % 5 === 0) return; const k = h3(x >> 1, (y / 5) | 0, s + 3); if (y % 5 >= 2 && k < .75) t.set(x, y, ['co4', 'pe2', 'le1', 'pa1', 'ru2', 'co5', 'br4'][Math.floor(k * 9) % 7]); }); t.rect(0, 0, 1, 16, 'br0'); t.rect(15, 0, 1, 16, 'br0'); }),
    tileWall: mk((t, s) => { t.fill('co4'); t.each((x, y) => { if (y >= 8) t.set(x, y, (x % 4 === 3 || y % 4 === 3) ? 'pa0' : 'pa1'); if (y === 8) t.set(x, y, 'pa0'); if (y < 8 && DET >= 2 && t.r(x, y) < .03) t.set(x, y, 'co3'); }); }),
    tileFloor: mk((t, s) => { t.each((x, y) => { t.set(x, y, ((x >> 2) + (y >> 2)) % 2 ? 'co4' : 'co3'); if (x % 4 === 3 || y % 4 === 3) t.set(x, y, 'co2'); }); }),
    brickIn: mk((t, s) => { t.each((x, y) => { const row = y >> 2, off = row % 2 ? 4 : 0, mort = y % 4 === 3 || ((x + off) % 8) === 7; t.set(x, y, mort ? 'co3' : (h3((x + off) >> 3, row, s) < .3 ? 'ru2' : 'ru1')); }); if (s === 1) { t.rect(4, 2, 8, 8, 'co1'); t.rect(5, 3, 6, 6, 'pa1'); t.rect(7, 3, 2, 6, 'co1'); t.rect(5, 5, 6, 1, 'co1'); } }),
    shopIn: mk((t, s) => { t.fill('co3'); t.rect(0, 0, 16, 2, ['bl0', 'pe0', 'mo3', 'pa0'][s]); t.rect(1, 3, 14, 10, 'co1'); t.rect(2, 4, 12, 8, s % 2 ? 'pa1' : 'tw2'); for (let i = 0; i < 4; i++) t.set(3 + i, 10 - i, 'pa2'); if (s === 2) { t.rect(4, 8, 3, 4, 'br3'); t.rect(9, 7, 3, 5, 'pe1'); } if (s === 3) { t.rect(4, 6, 8, 1, 'br2'); t.rect(5, 7, 1, 4, 'br2'); t.rect(10, 7, 1, 4, 'br2'); } t.rect(0, 13, 16, 3, 'co2'); }),
    rug: mk((t, s) => { t.fill('ru1'); t.each((x, y) => { if (x % 8 === 0 || y % 8 === 0) t.set(x, y, 'br3'); else if ((x + y) % 4 === 0) t.set(x, y, 'ru2'); }); }, 1),
  };
}
buildTiles(1);

// ---------- projection: screen X = ox + (x - y)a, screen Y = oy + (x + y)b - z c; nearer = larger x + y + z 2b/c ----------
let TPM = 8, SPX = 1, WPX = 1;
const FAM = { facade: ['plaster', 'win', 'winLit'], facadeWarm: ['plasterWarm', 'winWarm', 'winWarmLit'], facadeBrick: ['brick', 'winBrick', 'winLit'], facadeMarble: ['marble', 'winMarble', 'winMarbleLit'], facadeDark: ['plasterDark', 'win', 'winLit'] };
const FN = [null, [0, 0, 1], [1, 0, 0], [0, 1, 0], [.56, .56, .61]];
function proj(S, x, y, z) { return [S.ox + (x - y) * S.a, S.oy + (x + y) * S.b - z * S.c]; }
function frame(S) { const n = S.W * S.H; return { alb: new Uint8Array(n).fill(NONE), dep: new Float32Array(n).fill(-1e9), wx: new Float32Array(n), wy: new Float32Array(n), wz: new Float32Array(n), nrm: new Uint8Array(n), own: new Int16Array(n).fill(-1), edge: new Uint8Array(n) }; }
function wr(F, i, id, d, x, y, z, n, own) { if (id === NONE || d <= F.dep[i]) return false; F.dep[i] = d; F.alb[i] = id; F.wx[i] = x; F.wy[i] = y; F.wz[i] = z; F.nrm[i] = n; F.own[i] = own; F.edge[i] = 0; return true; }
function tex(name, u, v, seed, B) {
  const tu = Math.floor(u * TPM), tv = Math.floor(v * TPM), cu = Math.floor(u * TPM / 16), cv = Math.floor(v * TPM / 16);
  const fam = FAM[name];
  if (fam && B.shops && B.z1 != null) { const fromBottom = (B.z1 - B.z0) - v; if (fromBottom >= 0 && fromBottom < 2.25) { const k = h3(cu, 0, seed + 17), set = TILES[k < .4 ? 'shutter' : k < .75 ? 'shopDoor' : 'shopWin'], row = Math.max(0, Math.min(15, 15 - Math.floor(fromBottom * TPM * .89))); return set[(h3(cu, 1, seed) * set.length) | 0][row * 16 + (tu & 15)]; } }
  if (fam) name = (B.lit && h3(cu, cv, seed + 7) < B.lit) ? fam[2] : h3(cu, cv, seed + 3) < (B.wins == null ? .35 : B.wins) ? fam[1] : fam[0];
  const set = TILES[name] || TILES.plaster; return set[(h3(cu, cv, seed + 1) * set.length) | 0][(tv & 15) * 16 + (tu & 15)];
}
function bbox(S, pts) { let a = 1e9, b = 1e9, c = -1e9, d = -1e9; for (const p of pts) { const q = proj(S, p[0], p[1], p[2]); a = Math.min(a, q[0]); c = Math.max(c, q[0]); b = Math.min(b, q[1]); d = Math.max(d, q[1]); }
  return [Math.max(0, Math.floor(a)), Math.max(0, Math.floor(b)), Math.min(S.W - 1, Math.ceil(c)), Math.min(S.H - 1, Math.ceil(d))]; }
function sideMods(B, id, u, v, z, seed) {
  if (B.vines && DET >= 1) { const vines = B.vines * (DET >= 2 ? 1 : .6), col = Math.floor(u * TPM), c = vn(col / 3, seed, 9); if (c < vines) { const L = (h3(col, seed, 6) * .6 + .4) * (B.z1 - B.z0) * (1 - c / vines) * .9, tv = Math.floor(v * TPM);
    if (v < L) id = ID[v >= L - 1 / TPM ? 'mo4' : (h3(col, tv, 7) < .3 ? 'mo4' : ((col + tv) % 3 ? 'mo2' : 'mo3'))]; } }
  if (B.grime !== false && z - B.z0 < 2 / TPM) id = SH[id]; if (B.dark) id = SH[id]; return id;
}
function rasterBox(F, S, B, bi) {
  const { x0, y0, z0, x1, y1, z1 } = B, seed = B.seed !== undefined ? B.seed : bi * 7 + 3, W = S.W, a = S.a, b = S.b, c = S.c, k = 2 * b / c;
  if (B.top) { const [ax, ay, bx, by] = bbox(S, [[x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]]);
    for (let py = ay; py <= by; py++) { const q = (py + .5 - S.oy + z1 * c) / b; for (let px = ax; px <= bx; px++) { const r = (px + .5 - S.ox) / a, x = (q + r) / 2, y = (q - r) / 2; if (x < x0 || x > x1 || y < y0 || y > y1) continue;
      const i = py * W + px, d = x + y + z1 * k; if (d <= F.dep[i]) continue; const id = LT[tex(B.top, x, y, seed, B)]; if (wr(F, i, id, d, x, y, z1, 1, bi) && (x1 - x < 1.1 / TPM || y1 - y < 1.1 / TPM)) F.edge[i] = 1; } } }
  if (B.sx) { const [ax, ay, bx, by] = bbox(S, [[x1, y0, z0], [x1, y1, z0], [x1, y1, z1], [x1, y0, z1]]);
    for (let py = ay; py <= by; py++) for (let px = ax; px <= bx; px++) { const y = x1 - (px + .5 - S.ox) / a; if (y < y0 || y > y1) continue; const z = ((x1 + y) * b - (py + .5 - S.oy)) / c; if (z < z0 || z > z1) continue;
      const i = py * W + px, d = x1 + y + z * k; if (d <= F.dep[i]) continue; wr(F, i, sideMods(B, tex(B.sx, y, z1 - z, seed, B), y, z1 - z, z, seed), d, x1, y, z, 2, bi); } }
  if (B.sy) { const [ax, ay, bx, by] = bbox(S, [[x0, y1, z0], [x1, y1, z0], [x1, y1, z1], [x0, y1, z1]]);
    for (let py = ay; py <= by; py++) for (let px = ax; px <= bx; px++) { const x = (px + .5 - S.ox) / a + y1; if (x < x0 || x > x1) continue; const z = ((x + y1) * b - (py + .5 - S.oy)) / c; if (z < z0 || z > z1) continue;
      const i = py * W + px, d = x + y1 + z * k; if (d <= F.dep[i]) continue; wr(F, i, sideMods(B, tex(B.sy, x, z1 - z, seed + 11, B), x, z1 - z, z, seed + 11), d, x, y1, z, 3, bi); } }
}
// upright pixel sprite standing at (x, y, z); P screen pixels per sprite pixel
function rasterSprite(F, S, sp) {
  const P = sp.p || SPX, rows = sp.rows, h = rows.length, w = rows[0].length; let z0 = sp.z; if (sp.hang) z0 -= h * P / S.c;
  const [ax, ay] = proj(S, sp.x, sp.y, z0), k = 2 * S.b / S.c, d = sp.x + sp.y + z0 * k + (sp.dz == null ? .3 : sp.dz), left = Math.round(ax - w * P / 2), top = Math.round(ay - h * P);
  for (let j = 0; j < h; j++) { const row = rows[j]; for (let i = 0; i < w; i++) { const key = sp.map[row[i]]; if (!key) continue; const id = ID[key], zz = z0 + (h - j) * P / S.c;
    for (let yy = 0; yy < P; yy++) for (let xx = 0; xx < P; xx++) { const px = left + i * P + xx, py = top + j * P + yy; if (px < 0 || py < 0 || px >= S.W || py >= S.H) continue; wr(F, py * S.W + px, id, d, sp.x, sp.y, zz, 4, -2); } } }
}
function wirePoint(w, s) { const [p, q] = w.pts; return [p[0] + (q[0] - p[0]) * s, p[1] + (q[1] - p[1]) * s, p[2] + (q[2] - p[2]) * s - w.sag * 4 * s * (1 - s)]; }
function rasterWire(F, S, w) { const n = 500, k = 2 * S.b / S.c; for (let i = 0; i <= n; i++) { const [x, y, z] = wirePoint(w, i / n), [X, Y] = proj(S, x, y, z);
  for (let yy = 0; yy < WPX; yy++) for (let xx = 0; xx < WPX; xx++) { const px = Math.round(X) + xx, py = Math.round(Y) + yy; if (px < 0 || py < 0 || px >= S.W || py >= S.H) continue; wr(F, py * S.W + px, ID[w.c || 'tw0'], x + y + z * k + .05, x, y, z, 4, -3); } } }

// ---------- sprite makers (pixel art at 1 screen pixel per sprite pixel) ----------
const FOL = { moss: ['mo2', 'mo3', 'mo4', 'mo5'], leaf: ['le0', 'le1', 'le2', 'le3'], ginkgo: ['br2', 'br3', 'br4', 'br5'], blossom: ['bl0', 'bl1', 'bl2', 'bl3'], fig: ['mo2', 'mo3', 'le0', 'le1'] };
function treeSpr(seed, w = 26, h = 30, style = 'moss') {
  const f = FOL[style] || FOL.moss, rows = [], cw = w / 2, ch = h * .38;
  for (let j = 0; j < h; j++) { let r = ''; for (let i = 0; i < w; i++) { const dx = (i - cw + .5) / cw, dy = (j - ch) / ch, n = vn(i / 4.5, j / 4.5, seed) * .75 + vn(i / 1.7, j / 1.7, seed + 3) * .25, inC = dx * dx + dy * dy < .66 + n * .5 && j < h * .72;
    let c = '.'; if (inC) { const v = n - dy * .4 - dx * .12; c = v > .86 ? 'd' : v > .6 ? 'c' : v > .36 ? 'b' : 'a'; }
    else if (j >= h * .45 && Math.abs(i - cw + .5) < Math.max(1.2, (j - h * .45) / (h * .55) * 3.2) && j > h * .5) c = i < cw ? 't' : 'u';
    else if (j >= h * .5 && j < h * .8 && h3(i, 7, seed) < .08 && Math.abs(i - cw) < cw * .7) c = 't';
    r += c; } rows.push(r); }
  return { rows, map: { a: f[0], b: f[1], c: f[2], d: f[3], t: 'br1', u: 'br0' } };
}
const BUSH = { moss: ['mo2', 'mo3', 'mo4'], leaf: ['le0', 'le1', 'le2'], flowers: ['le1', 'le2', 'bl2'], fern: ['mo3', 'le0', 'le1'] };
function bushSpr(seed, w = 12, h = 6, style = 'moss') { const f = BUSH[style] || BUSH.moss, rows = []; for (let j = 0; j < h; j++) { let r = ''; for (let i = 0; i < w; i++) { const dx = (i - w / 2 + .5) / (w / 2), dy = (j - h + .5) / h, n = h3(i, j, seed);
  r += (dx * dx + dy * dy < .85 + n * .3) ? (n > .72 ? 'c' : n > .36 ? 'b' : 'a') : '.'; } rows.push(r); } return { rows, map: { a: f[0], b: f[1], c: f[2] } }; }
function lampSpr(h = 56, lit = true) { const rows = ['.bbbb.', 'blllb.'.slice(0, 6), 'bbbbbb', '...a..', '...a..']; rows[1] = 'blllbb'.replace(/l/g, 'l'); for (let j = 0; j < h; j++) rows.push(j > h - 3 ? '..aaa.' : '...a..'); return { rows, map: { a: 'co1', b: 'co2', l: lit ? 'br6' : 'co3' } }; }
const SPR = {
  bench: { rows: ['aaaaaaaaaaaaaa', 'bbbbbbbbbbbbbb', 'aaaaaaaaaaaaaa', 'c............c', 'c............c', 'c............c'], map: { a: 'br3', b: 'br2', c: 'co1' } },
  stand: { rows: ['aaaaaaa', 'abbbbba', 'abcbcba', 'abbbbba', 'aaaaaaa', '...a...', '...a...', '...a...', '...a...', '...a...', '...a...', '...a...', '..a.a..', '.a...a.'], map: { a: 'co1', b: 'tw6', c: 'tw3' } },
  standDown: { rows: ['a........', '.a.....aa', '..aaaaabb', '.....aabb'], map: { a: 'co1', b: 'tw6' } },
  caseOpen: { rows: ['..aaaaaaaa..', '.abbbbbbbba.', 'abbcbbbbcbba', 'abbbbbcbbbba', '.aaaaaaaaaa.'], map: { a: 'tw1', b: 'ru1', c: 'br5' } },
  sheet: { rows: ['aaa', 'bab', 'aaa'], map: { a: 'tw7', b: 'tw5' } },
  sheet2: { rows: ['aaaa', 'abba', 'aaaa'], map: { a: 'tw6', b: 'tw4' } },
  cassette: { rows: ['aaaa', 'abba', 'aaaa'], map: { a: 'tw2', b: 'co4' } },
  cup: { rows: ['aa', 'bb'], map: { a: 'co5', b: 'co3' } },
  bird: { rows: ['.a.', 'aab'], map: { a: 'tw3', b: 'br3' } },
  drum: { rows: ['.aaaaaaa.', 'abbbbbbba', 'acccccccа'.replace('а', 'a'), 'adddddddа'.replace('а', 'a'), 'addedddda', 'acccccccа'.replace('а', 'a'), '.aaaaaaa.', '.f.....f.', 'f.......f'], map: { a: 'br3', b: 'pe3', c: 'br4', d: 'ru2', e: 'br5', f: 'br1' } },
  amp: { rows: ['aaaaaaaa', 'abbbbbba', 'abccccba', 'abcddcba', 'abccccba', 'abbbbbba', 'aaaaaaaa'], map: { a: 'tw1', b: 'tw2', c: 'co1', d: 'co2' } },
  chair: { rows: ['a...', 'a...', 'aaaa', 'a..a', 'a..a'], map: { a: 'co1' } },
  horn: { rows: ['...aaaa..', '..abbbba.', '.ab....ba', '.ab..cccc', '.ab.cddddc', '..abcddddc', '...bbcdddc', '.....cccc.'].map(r => r.padEnd(10, '.')), map: { a: 'br2', b: 'br4', c: 'br3', d: 'br5' } },
  bell: { rows: ['..a..', '.bbb.', '.bcb.', 'bcccb', 'bbbbb', '..d..'], map: { a: 'co1', b: 'br3', c: 'br4', d: 'br5' } },
  guitarH: { rows: ['.a.', '.a.', '.a.', 'bbb', 'bcb', 'bbb', 'bbb'], map: { a: 'br1', b: 'br3', c: 'tw0' } },
  speakerPole: { rows: ['aaaa', 'abba', 'abba', 'aaaa', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', '.c..', 'ccc.'], map: { a: 'tw1', b: 'co2', c: 'co1' } },
  bannerV: { rows: ['aaaa', 'bbbb', 'bccb', 'bbbb', 'bccb', 'bbbb', 'bbbb', 'bccb', 'bbbb', 'b..b'], map: { a: 'br3', b: 'bl0', c: 'bl2' } },
  bannerG: { rows: ['aaaa', 'bbbb', 'bccb', 'bbbb', 'bccb', 'bbbb', 'bbbb', 'bccb', 'bbbb', 'b..b'], map: { a: 'br3', b: 'mo3', c: 'le2' } },
  speakers: { rows: ['aaaaaa', 'abbbba', 'abccba', 'abbbba', 'aaaaaa', 'abbbba', 'abccba', 'abbbba', 'aaaaaa'], map: { a: 'tw1', b: 'co1', c: 'co3' } },
  bike: { rows: ['..a....', '.aaaaa.', 'b.a..ab', 'bbb.bbb', '.b...b.'], map: { a: 'ru1', b: 'tw1' } },
  pot: { rows: ['.aa.', 'abba', 'abba', '.aa.'], map: { a: 'ru1', b: 'ru2' } },
  table: { rows: ['.aaaa.', 'abbbba', '.aaaa.', '..c...', '..c...', '.ccc..'], map: { a: 'co4', b: 'co5', c: 'co1' } },
  chair: { rows: ['a...', 'a...', 'aaaa', 'a..a', 'a..a'], map: { a: 'co1' } },
  podium: { rows: ['aaaaa', 'abbba', 'abbba', 'abbba'], map: { a: 'br1', b: 'br2' } },
  cloth1: { rows: ['aaaa', 'aaaa', 'aaaa', 'aaaa', 'bbbb'], map: { a: 'pa1', b: 'pa0' } },
  cloth2: { rows: ['aaa', 'aaa', 'aaa', 'aaa', 'aaa', 'bbb'], map: { a: 'bl2', b: 'bl1' } },
  cloth3: { rows: ['aaaaa', 'aaaaa', 'aaaaa', 'bbbbb'], map: { a: 'pe2', b: 'pe1' } },
  cloth4: { rows: ['aa', 'aa', 'aa', 'aa', 'aa', 'aa', 'bb'], map: { a: 'tw6', b: 'tw5' } },
  table: { rows: ['.aaaa.', 'abbbba', '.aaaa.', '..c...', '..c...', '.ccc..'], map: { a: 'co4', b: 'co5', c: 'co1' } },
  chair: { rows: ['a...', 'a...', 'aaaa', 'a..a', 'a..a'], map: { a: 'co1' } },
  podium: { rows: ['aaaaa', 'abbba', 'abbba', 'abbba'], map: { a: 'br1', b: 'br2' } },
  cloth1: { rows: ['aaaa', 'aaaa', 'aaaa', 'aaaa', 'bbbb'], map: { a: 'pa1', b: 'pa0' } },
  cloth2: { rows: ['aaa', 'aaa', 'aaa', 'aaa', 'aaa', 'bbb'], map: { a: 'bl2', b: 'bl1' } },
  cloth3: { rows: ['aaaaa', 'aaaaa', 'aaaaa', 'bbbbb'], map: { a: 'pe2', b: 'pe1' } },
  cloth4: { rows: ['aa', 'aa', 'aa', 'aa', 'aa', 'aa', 'bb'], map: { a: 'tw6', b: 'tw5' } },
  chairRow: { rows: ['a.a.a.a.a.a.', 'aaaaaaaaaaaa', 'b.b.b.b.b.b.'], map: { a: 'co1', b: 'co1' } },
  bin: { rows: ['aaaa', 'abba', 'abba', 'abba', 'aaaa'], map: { a: 'co1', b: 'co2' } },
  barrel: { rows: ['.aaa.', 'abbba', 'aaaaa', 'abbba', '.aaa.'], map: { a: 'ru0', b: 'ru1' } },
  lantern: { rows: ['..e..', '.ccc.', 'aaaaa', 'abaaa', 'aaaaa', '.ccc.'], map: { a: 'ru2', b: 'br6', c: 'br3', e: 'co1' } },
  telescope: { rows: ['....aa', '...aab', '..aa..', '.a.a..', '..a...', '.a.a..', 'a...a.'], map: { a: 'co1', b: 'pa2' } },
  statue: { rows: ['..aa..', '.abba.', '..bb..', '.bbbb.', 'b.bb.b', '..bb..', '..bb..', '.b..b.', '.b..b.', 'cccccc', 'cddddc'], map: { a: 'mo4', b: 'mo3', c: 'co4', d: 'co3' } },
  harp: { rows: ['a.....', 'ab....', 'a.b...', 'a..b..', 'a...b.', 'a....b', 'aaaaaa'], map: { a: 'br3', b: 'tw6' } },
  pedestal: { rows: ['.aaaa.', 'abbbba', '.cccc.', '.cddc.', '.cddc.', 'cccccc'], map: { a: 'ne1', b: 'ne1', c: 'co4', d: 'co3' } },
  couch: { rows: ['aaaaaaaaaa', 'abbbbbbbba', 'abbbbbbbba', 'a........a'], map: { a: 'ru0', b: 'ru1' } },
  turntable: { rows: ['aaaaaa', 'abbbca', 'aaaaaa', 'd....d'], map: { a: 'br1', b: 'tw1', c: 'co4', d: 'co1' } },
  crate: { rows: ['aaaaaa', 'abbbba', 'abbbba', 'aaaaaa'], map: { a: 'br1', b: 'br2' } },
  // in front of facades: a pile of fallen stone and a plank, and boards leaning on a wall (inaccessible doors)
  rubble: { rows: ['......bb......', '.....bbe.c....', '...ccbbdcdc...', '..cddeddbddc..', '.cdddddeddddc.', 'cddeddddddeddc', '.aaaaaaaaaaaa.'], map: { a: 'co1', b: 'br2', c: 'co4', d: 'co3', e: 'co2' } },
  planks: (() => { const W = 8, H = 16, g = Array.from({ length: H }, () => Array(W).fill('.'));
    for (const [xt, xb, top, l, d] of [[1, 0, 0, 'a', 'b'], [4, 3, 3, 'c', 'a'], [6, 6, 6, 'e', 'f']]) for (let j = top; j < H - 1; j++) { const x = Math.round(xt + (xb - xt) * (j - top) / (H - 2 - top)); g[j][x] = l; if (x + 1 < W) g[j][x + 1] = d; }
    for (let i = 0; i < W - 1; i++) g[H - 1][i] = 'g'; return { rows: g.map(r => r.join('')), map: { a: 'br2', b: 'br1', c: 'br3', e: 'co3', f: 'co2', g: 'co1' } }; })(),
};
// ---------- tutorial props (the instrument workshop, the rehearsal room, the camp) ----------
// A bookcase of scores in four states of damage (0 whole .. 3 nearly gone) and the heap it leaves.
function bookcaseSpr(stage) {
  const W = 32, H = 45, g = Array.from({ length: H }, () => Array(W).fill('.')), set = (x, y, c) => { if (x >= 0 && y >= 0 && x < W && y < H) g[y][x] = c; };
  const BOOKS = 'hijklmnopq', shelfY = [11, 21, 31, 41];
  // how far each row leans (the frame racks as it breaks)
  const lean = y => stage >= 3 ? Math.round((H - y) / H * 3) : stage === 2 ? Math.round((H - y) / H * 1.2) : 0;
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const sx = x + lean(y); let c = 'b';
    if (x < 2 || x >= W - 2) c = x === 0 || x === W - 1 ? 'a' : 'c';
    else if (y < 2) c = y === 0 ? 'd' : 'c';
    else if (y >= H - 3) c = y === H - 1 ? 'a' : 'c';
    else if (shelfY.includes(y) || shelfY.includes(y - 1)) c = shelfY.includes(y) ? 'd' : 'a';
    set(sx, y, c);
  }
  // books: spines of mixed widths and heights, a pale band near the top of some
  for (let r = 0; r < 4; r++) {
    const base = shelfY[r] - 1; let x = 2;
    while (x < W - 2) {
      const w = 1 + ((h3(x, r, 31) * 3) | 0), ht = 6 + ((h3(x, r, 32) * 3) | 0), col = BOOKS[(h3(x, r, 33) * BOOKS.length) | 0];
      const gone = h3(x, r, 34 + stage) < [0, .22, .5, .8][stage], fallen = gone && h3(x, r, 36) < .45 && stage < 3;
      if (!gone) for (let i = 0; i < w && x + i < W - 2; i++) for (let j = 0; j < ht; j++) set(x + i + lean(base - j), base - j, j === ht - 2 && w > 1 ? 'r' : j === ht - 1 ? 's' : col);
      else if (fallen) for (let i = 0; i < Math.min(5, W - 2 - x); i++) for (let j = 0; j < 2; j++) set(x + i + lean(base - j), base - j, j ? 's' : col);
      x += w + (gone && !fallen ? 0 : 0);
    }
  }
  if (stage >= 1) { for (let k = 0; k < 6 + stage * 5; k++) { const x = 2 + ((h3(k, stage, 41) * (W - 4)) | 0), y = 2 + ((h3(k, stage, 42) * (H - 5)) | 0); if (g[y][x] === 'b') set(x, y, 'a'); } for (let y = 3; y < 9 + stage * 3; y++) set(W - 3 - ((y / 3) | 0) % 2 + lean(y), y, 'a'); }
  if (stage >= 2) { // a shelf has snapped and hangs; the top corner is gone
    for (let i = 0; i < 12; i++) { set(4 + i + lean(22), 21 + ((i / 3) | 0), 'd'); set(4 + i + lean(22), 22 + ((i / 3) | 0), 'a'); if (i < 9) { g[21][Math.min(W - 1, 4 + i + lean(21))] = 'b'; g[22][Math.min(W - 1, 4 + i + lean(22))] = 'b'; } }
    for (let y = 0; y < 5; y++) for (let x = 0; x < 7 - y; x++) g[y][x + lean(y)] = '.';
  }
  if (stage >= 3) { for (let y = 0; y < 9; y++) for (let x = W - 12 + y; x < W + 3; x++) if (x < W) g[y][x] = '.'; for (let x = 6; x < W - 6; x++) if (h3(x, 3, 44) < .5) { g[12][x] = '.'; g[11][x] = h3(x, 4, 45) < .5 ? '.' : g[11][x]; } }
  return { rows: g.map(r => r.join('')), map: { a: 'br0', b: 'br1', c: 'br2', d: 'br3', h: 'ru1', i: 'ru2', j: 'pa0', k: 'pa1', l: 'le0', m: 'le1', n: 'pe0', o: 'pe1', p: 'bl0', q: 'tw4', r: 'pe3', s: 'tw6' } };
}
SPR.bookcase0 = bookcaseSpr(0); SPR.bookcase1 = bookcaseSpr(1); SPR.bookcase2 = bookcaseSpr(2); SPR.bookcase3 = bookcaseSpr(3);
SPR.bookHeap = (() => { const W = 30, H = 9, g = Array.from({ length: H }, () => Array(W).fill('.')), BOOKS = 'hijklmno';
  for (let x = 0; x < W; x++) { const top = Math.round(7 - 6 * Math.exp(-Math.pow((x - 14) / 9, 2))); for (let y = top; y < H; y++) g[y][x] = y === H - 1 ? 'a' : h3(x >> 1, y >> 1, 51) < .45 ? 'c' : BOOKS[(h3(x >> 2, y >> 1, 52) * BOOKS.length) | 0]; if (top < H && h3(x, 0, 53) < .5) g[top][x] = 's'; }
  for (let i = 0; i < 9; i++) { g[2 + ((i / 3) | 0)][4 + i] = 'd'; g[3 + ((i / 3) | 0)][18 + i] = 'd'; }
  return { rows: g.map(r => r.join('')), map: { a: 'br0', c: 'br2', d: 'br3', h: 'ru1', i: 'ru2', j: 'pa0', k: 'pa1', l: 'le0', m: 'le1', n: 'pe0', o: 'pe1', s: 'tw6' } }; })();
// a hanging bell (it swings when a note rings it), a practice target on a post, the module card you pick up
SPR.chime = { rows: ['...aa...', '...aa...', '..bccb..', '.bccccb.', '.bcdccb.', 'bccdcccb', 'bccdcccb', 'bbbbbbbb', '..eff...', '...ff...'], map: { a: 'co1', b: 'br3', c: 'br5', d: 'br6', e: 'br2', f: 'br1' } };
SPR.chimeRung = { rows: ['...aa...', '...aa...', '..bddb..', '.bddddb.', '.bdddddb', 'bddddddb', 'bddddddb', 'bbbbbbbb', '....eff.', '.....ff.'], map: { a: 'co1', b: 'br4', d: 'br6', e: 'br2', f: 'br1' } };
SPR.target = { rows: ['....aaaaa....', '..aabbbbbaa..', '.abbbcccbbba.', '.abbcccccbba.', 'abbccdddccbba', 'abbccdedccbba', 'abbccdddccbba', '.abbcccccbba.', '.abbbcccbbba.', '..aabbbbbaa..', '....aaaaa....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '.....fff.....', '....fffff....', '...fffffff...', '..ggggggggg..'], map: { a: 'br1', b: 'pe1', c: 'pe3', d: 'wr1', e: 'pe3', f: 'br2', g: 'br0' } };
SPR.targetHit = { rows: SPR.target.rows, map: { a: 'br2', b: 'pe2', c: 'bl4', d: 'pe3', e: 'bl4', f: 'br2', g: 'br0' } };
SPR.cardChorus = { rows: ['aaaaaaaaa', 'abbbbbbba', 'abcbcbcba', 'abbbbbbba', 'abdddddba', 'abbbbbbba', 'aaaaaaaaa'], map: { a: 'tw1', b: 'pa1', c: 'pa3', d: 'pa0' } };
SPR.cardDistortion = { rows: SPR.cardChorus.rows, map: { a: 'tw1', b: 'pe1', c: 'pe3', d: 'pe0' } };
SPR.plinth = { rows: ['.aaaaaaa.', 'abbbbbbba', '.ccccccc.', '.cdddddc.', '.cdddddc.', '.cdddddc.', 'ccccccccc'], map: { a: 'co5', b: 'co4', c: 'co4', d: 'co3' } };
// the camp: tents in three cloths, the fire's logs, a signpost, a pole for the lantern line
function tentSpr(c0, c1, c2) { const W = 44, H = 30, g = Array.from({ length: H }, () => Array(W).fill('.')), ax = 15;
  for (let j = 0; j < H; j++) { const t = j / (H - 1), l = Math.round(ax - t * 14), r = Math.round(ax + 2 + t * 26); for (let i = l; i <= r && i < W; i++) g[j][i] = i <= ax + Math.round(t * 3) ? 'a' : ((i + j) % 9 === 0 ? 'c' : 'b'); }
  for (let j = 14; j < H; j++) for (let i = 6; i <= 11; i++) if (i - 6 <= (j - 14) * .5 + 1) g[j][i + Math.round((H - 1 - j) * .12)] = 'd';
  for (let j = 0; j < 3; j++) g[j][ax] = 'e';
  return { rows: g.map(r => r.join('')), map: { a: c1, b: c0, c: c2, d: 'tw1', e: 'br1' } }; }
SPR.tentA = tentSpr('pe1', 'pe2', 'pe0'); SPR.tentB = tentSpr('pa0', 'pa1', 'tw4'); SPR.tentC = tentSpr('bl0', 'bl1', 'tw4');
SPR.logs = { rows: ['..a....a..', '.abb..bba.', 'abbbbbbbba', '.aaaaaaaa.'], map: { a: 'br0', b: 'br1' } };
SPR.sign = { rows: ['aaaaaaaaa', 'abbbbbbba', 'abcbcbcba', 'abbbbbbba', 'aaaaaaaaa', '....a....', '....a....', '....a....', '....a....', '....a....', '....a....'], map: { a: 'br1', b: 'br3', c: 'br5' } };
SPR.pole = { rows: ['aaa'].concat(Array(46).fill('.b.')), map: { a: 'br2', b: 'br1' } };

// ---------- light: shadows and occlusion ----------
function boxGrid(S, pad) { const cs = 2; let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9, zmax = -1e9; for (const B of S.boxes) { x0 = Math.min(x0, B.x0 - pad); y0 = Math.min(y0, B.y0 - pad); x1 = Math.max(x1, B.x1 + pad); y1 = Math.max(y1, B.y1 + pad); zmax = Math.max(zmax, B.z1); }
  const nx = Math.ceil((x1 - x0) / cs) + 1, ny = Math.ceil((y1 - y0) / cs) + 1, cells = Array.from({ length: nx * ny }, () => []);
  S.boxes.forEach((B, i) => { const a = Math.floor((B.x0 - pad - x0) / cs), b = Math.floor((B.x1 + pad - x0) / cs), c = Math.floor((B.y0 - pad - y0) / cs), d = Math.floor((B.y1 + pad - y0) / cs); for (let gy = c; gy <= d; gy++) for (let gx = a; gx <= b; gx++) cells[gy * nx + gx].push(i); });
  return { cs, x0, y0, nx, ny, cells, zmax, seen: new Int32Array(S.boxes.length), stamp: 0 }; }
function cellOf(G, x, y) { const gx = Math.floor((x - G.x0) / G.cs), gy = Math.floor((y - G.y0) / G.cs); return gx < 0 || gy < 0 || gx >= G.nx || gy >= G.ny ? null : G.cells[gy * G.nx + gx]; }
function slab(B, ox, oy, oz, dx, dy, dz) { let t0 = .001, t1 = 1e9;
  if (Math.abs(dx) < 1e-9) { if (ox < B.x0 || ox > B.x1) return false; } else { let ta = (B.x0 - ox) / dx, tb = (B.x1 - ox) / dx; if (ta > tb) { const q = ta; ta = tb; tb = q; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; if (t0 > t1) return false; }
  if (Math.abs(dy) < 1e-9) { if (oy < B.y0 || oy > B.y1) return false; } else { let ta = (B.y0 - oy) / dy, tb = (B.y1 - oy) / dy; if (ta > tb) { const q = ta; ta = tb; tb = q; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; if (t0 > t1) return false; }
  let ta = (B.z0 - oz) / dz, tb = (B.z1 - oz) / dz; if (ta > tb) { const q = ta; ta = tb; tb = q; } if (ta > t0) t0 = ta; if (tb < t1) t1 = tb; return t0 <= t1; }
function rayGrid(S, G, ox, oy, oz, dx, dy, dz) { const st = ++G.stamp, hxy = Math.hypot(dx, dy), L = dz > 0 ? Math.min(80, (G.zmax - oz) / dz * hxy) : 80, step = G.cs * .5, n = Math.ceil(L / step) + 1, ux = hxy > 1e-6 ? dx / hxy : 0, uy = hxy > 1e-6 ? dy / hxy : 0;
  for (let k = 0; k <= n; k++) { const c = cellOf(G, ox + ux * k * step, oy + uy * k * step); if (!c) continue; for (const i of c) { if (G.seen[i] === st) continue; G.seen[i] = st; const B = S.boxes[i]; if (B.noShadow || B.z1 < oz) continue; if (slab(B, ox, oy, oz, dx, dy, dz)) return true; } } return false; }
function blurF(src, W, H, r, mask) { const a = Float32Array.from(src); if (r < 1) return a; const tmp = new Float32Array(a.length); for (let pass = 0; pass < 2; pass++) {
  for (let y = 0; y < H; y++) { let acc = 0, cnt = 0; const row = y * W; for (let x = -r; x < W; x++) { const xa = x + r, xs = x - r - 1; if (xa < W && mask[row + xa]) { acc += a[row + xa]; cnt++; } if (xs >= 0 && mask[row + xs]) { acc -= a[row + xs]; cnt--; } if (x >= 0) tmp[row + x] = cnt ? acc / cnt : a[row + x]; } }
  for (let x = 0; x < W; x++) { let acc = 0, cnt = 0; for (let y = -r; y < H; y++) { const ya = y + r, ys = y - r - 1; if (ya < H && mask[ya * W + x]) { acc += tmp[ya * W + x]; cnt++; } if (ys >= 0 && mask[ys * W + x]) { acc -= tmp[ys * W + x]; cnt--; } if (y >= 0) a[y * W + x] = cnt ? acc / cnt : tmp[y * W + x]; } } } return a; }

function geom(S) {
  TPM = S.tpm || 8; SPX = S.spx || 1; WPX = S.wpx || 1;
  const F = frame(S), W = S.W, H = S.H, n = W * H;
  S.boxes.forEach((B, i) => { if (!B.shadowOnly) rasterBox(F, S, B, i); });
  const sprites = S.sprites.map(s => { const base = s.k === 'custom' ? null : SPR[s.k] || (s.k === 'tree' ? treeSpr(s.seed || 3, s.w, s.h, s.style) : s.k === 'bush' ? bushSpr(s.seed || 2, s.w, s.h, s.style) : s.k === 'lamp' ? lampSpr(s.h, s.lit) : null); return Object.assign({}, base, s); });
  (S.wires || []).forEach(w => { rasterWire(F, S, w); (w.bulbs || []).forEach(s => { const [x, y, z] = wirePoint(w, s); sprites.push({ rows: ['a', 'b'], map: { a: 'co1', b: w.bulb || 'br6' }, x, y, z: z - .02, dz: .1, hang: true }); }); });
  sprites.forEach(sp => rasterSprite(F, S, sp));
  const L = S.sun.dir, ll = Math.hypot(L[0], L[1], L[2]), lx = L[0] / ll, ly = L[1] / ll, lz = L[2] / ll;
  const sh = new Float32Array(n), mask = new Uint8Array(n), occ = new Float32Array(n), GS = boxGrid(S, 0), GA = boxGrid(S, 2.2);
  for (let i = 0; i < n; i++) {
    if (F.alb[i] === NONE) continue; mask[i] = 1; const nr = F.nrm[i], N = FN[nr], x = F.wx[i], y = F.wy[i], z = F.wz[i], nd = N[0] * lx + N[1] * ly + N[2] * lz;
    sh[i] = (nd <= 0 && nr !== 4) ? 0 : rayGrid(S, GS, x + N[0] * .03, y + N[1] * .03, z + N[2] * .03 + .01, lx, ly, lz) ? 0 : 1;
    if (nr !== 4) { let o = 0; const cand = cellOf(GA, x, y) || []; for (let ci = 0; ci < cand.length; ci++) { const bi = cand[ci]; if (bi === F.own[i]) continue; const B = S.boxes[bi];
      const qx = x < B.x0 ? B.x0 : x > B.x1 ? B.x1 : x, qy = y < B.y0 ? B.y0 : y > B.y1 ? B.y1 : y, qz = z < B.z0 ? B.z0 : z > B.z1 ? B.z1 : z, vx = qx - x, vy = qy - y, vz = qz - z; if (vx * N[0] + vy * N[1] + vz * N[2] < -.02) continue;
      const d = Math.sqrt(vx * vx + vy * vy + vz * vz); if (d < 2.2) o += Math.exp(-d * 2.4); } occ[i] = o; }
  }
  return { F, sh, mask, occ, blur: {}, W, H, sun: [lx, ly, lz] };
}

// ---------- shade: look (palette is set before) + environment -> RGBA ----------
// L: { retro:{k,bias,tint}, dither 0..1, aoK, aoMin, soft, sat, edge, fog (scale), contrast }
// E: { amb, sunCol, lights[], fog{c,a,z,kz,d0,kd,max}, sky[], stars, wet, snow, lift, blobs[] }
function shade(G, S, L, E, out) {
  const { F, W, H } = G, n = W * H, [lx, ly, lz] = G.sun, R = L.retro, dith = L.dither, lt = L.light || [1, 1, 1], amb = E.amb.map((v, i) => v * lt[i]), sc = E.sunCol.map((v, i) => v * (1 + (lt[i] - 1) * .4)), fg = E.fog;
  const soft = Math.round(L.soft); if (!G.blur[soft]) G.blur[soft] = blurF(G.sh, W, H, soft, G.mask); const sh = G.blur[soft];
  const lift = E.lift || 0, ambK = 1 + lift * .18, biasK = R.bias + lift * .3, fogK = (L.fog == null ? 1 : L.fog) * (1 - lift * .35);
  const sky = E.sky.map(k => ID[k]), ns = sky.length, sat = L.sat == null ? 1 : L.sat;
  for (let i = 0; i < n; i++) {
    const px = i % W + (E.px0 || 0), py = ((i / W) | 0) + (E.py0 || 0), bd = .5 + (bay(px, py) - .5) * dith; let r, g, b; let id = F.alb[i];
    if (id === NONE) { // sky + far city
      const f = clamp(py / ((E.skyPx || H) * (E.skyH || 1)), 0, .999) * (ns - 1), k = Math.floor(f), fr = clamp((f - k - .25) / .5, 0, 1);
      let sid = (dith > 0 ? fr > bay(px, py) * dith + (1 - dith) * .5 : fr > .5) ? sky[Math.min(ns - 1, k + 1)] : sky[k];
      if (E.stars && k === 0 && h3(px, py, 9) < E.stars) sid = ID[h3(px, py, 8) < .3 ? 'tw7' : 'tw5'];
      const far = E.far ? E.far(px, py, bd) : -1; if (far >= 0) sid = far;
      const c = RGBF[sid]; r = c[0]; g = c[1]; b = c[2];
    } else {
      const x = F.wx[i], y = F.wy[i], z = F.wz[i], nr = F.nrm[i], N = FN[nr];
      if (E.snow && nr === 1 && z > -.5 && vn(x * 2.4, y * 2.4, 77) * .7 + vn(x * .5, y * .5, 78) * .3 + (bay(px, py) - .5) * .5 > .62 - E.snow * .22) id = h3(px, py, 5) < .85 ? ID.co5 : ID.tw7;
      if (EMI[id]) { const c = RGBF[id]; r = c[0] * 1.08; g = c[1] * 1.08; b = c[2] * 1.08; }
      else {
        let ao = 1; if (nr !== 4) { let o = G.occ[i] * L.aoK; if (nr === 1 && E.blobs) for (const bl of E.blobs) { const d = Math.hypot(x - bl.x, y - bl.y) / bl.r; if (d < 1 && Math.abs(z - bl.z) < .4) o += .55 * (1 - d * d); } ao = Math.max(L.aoMin, 1 - o); }
        let nd = N[0] * lx + N[1] * ly + N[2] * lz; if (nr === 4) nd = .55 + .3 * nd; nd = Math.max(0, nd) * sh[i];
        let lr = amb[0] * ao * ambK + sc[0] * nd, lg = amb[1] * ao * ambK + sc[1] * nd, lb = amb[2] * ao * ambK + sc[2] * nd;
        for (const P of E.lights) { const vx = P.x - x, vy = P.y - y, vz = P.z - z, d2 = vx * vx + vy * vy + vz * vz, d = Math.sqrt(d2) + 1e-6; if (d > P.r * 2.6) continue;
          let pd = (vx * N[0] + vy * N[1] + vz * N[2]) / d; pd = nr === 4 ? .6 + .4 * pd : pd; if (pd <= 0) continue; const f = P.i * pd / (1 + d2 / (P.r * P.r) * 3) * (1 - d / (P.r * 2.6)) * Math.sqrt(ao);
          lr += P.c[0] * f; lg += P.c[1] * f; lb += P.c[2] * f; }
        const lum = Math.max(.04, lr * .3 + lg * .5 + lb * .2);
        let st = Math.floor(Math.log2(lum) * R.k + biasK + bd);
        if (L.edge && F.edge[i] && nd > .25) st += 1;
        if (E.wet && nr === 1 && Math.abs(z) < .06 && vn(x * 1.4, y * 1.4, 31) > .7) st += 1;
        st = Math.max(-5, Math.min(2, st)); let id2 = id; while (st < 0) { id2 = SH[id2]; st++; } while (st > 0) { id2 = LT[id2]; st--; }
        const c2 = RGBF[id2], tm = R.tint; r = c2[0] * (1 - tm + tm * lr / lum); g = c2[1] * (1 - tm + tm * lg / lum); b = c2[2] * (1 - tm + tm * lb / lum);
      }
      if (fg) { let f = Math.min(fg.max, Math.max(0, fg.a + (fg.z - z) * fg.kz + (fg.d0 - (x + y)) * fg.kd)) * fogK;
        f = dith > 0 ? Math.floor(f * 4 + .5 + (bay(px, py) - .5) * dith) / 4 : Math.round(f * 4) / 4; f = clamp(f, 0, .9);
        r += (fg.c[0] - r) * f; g += (fg.c[1] - g) * f; b += (fg.c[2] - b) * f; }
    }
    if (sat !== 1) { const y0 = r * .3 + g * .59 + b * .11; r = y0 + (r - y0) * sat; g = y0 + (g - y0) * sat; b = y0 + (b - y0) * sat; }
    out[i] = (0xff000000 | (clamp(b * 255, 0, 255) << 16) | (clamp(g * 255, 0, 255) << 8) | clamp(r * 255, 0, 255)) >>> 0;
  }
}

root.ENV3 = { tiles: () => TILES, lampSpr, FAM,  KEYS, ID, NONE, SH, LT, EMI, RGBF, setPalette, BAY, bay, h3, vn, clamp, buildTiles, geom, shade, proj, wirePoint, treeSpr, bushSpr, SPR, hexF };
})(typeof window !== 'undefined' ? window : globalThis);
