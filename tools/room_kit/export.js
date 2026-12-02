#!/usr/bin/env node
// Exports the Room Kit's Soft Stone look (tools/room_kit/eng.js + looks.js, the renderer of the "Last Hub
// Room Kit" drafts) as JSON for the Unity importer (SynthGame > City > Import Room Kit (Soft Stone)):
// the Soft Stone palette with its ramp links, every tile at detail 2, the prop sprites (plus baked trees,
// bushes and lamps), the times of day, the weathers and the look's shading numbers. Run from the repo root:
//   node tools/room_kit/export.js
const fs = require('fs'), path = require('path');
const root = path.resolve(__dirname, '../..');
require(path.join(__dirname, 'eng.js'));
require(path.join(__dirname, 'looks.js'));
const E = globalThis.ENV3, LOOKS = globalThis.LOOKS, TIMES = globalThis.TIMES, WEATHERS = globalThis.WEATHERS;

const b64 = a => Buffer.from(a).toString('base64');
const r3 = v => Math.round(v * 1000) / 1000;
const KIT_KEYS = E.KEYS.slice(0, 50);   // tw0 .. pe3, ne0, ne1 (the kit's 50 colours; wr0 / wr1 are its fixed extras)

// ---- palette
const look = LOOKS.stone;
const palette = {
  name: 'Soft Stone',
  hex: KIT_KEYS.map(k => look.palette[k]),
  sh: KIT_KEYS.map(k => E.SH[E.ID[k]]), lt: KIT_KEYS.map(k => E.LT[E.ID[k]]), emi: KIT_KEYS.map(k => E.EMI[E.ID[k]]),
};

// ---- tiles at detail 2 (the Room Kit's level, with its quieter paving)
E.buildTiles(2);
const T = E.tiles();
const tiles = Object.keys(T).map(name => ({ name, variants: T[name].map(v => b64(v)) }));

// ---- sprites: palette-id grids (255 = clear), 1 screen pixel per sprite pixel at game scale
const sprites = [];
const SOLID = { crate: .35, barrel: .35, bin: .3, pot: .25, statue: .5, lamp: .2, lampOff: .2, speakerPole: .2, bike: .4 };
function add(name, base) {
  const rows = base.rows, h = rows.length, w = Math.max(...rows.map(r => r.length)), px = new Uint8Array(w * h).fill(255);
  rows.forEach((row, j) => { for (let i = 0; i < row.length; i++) { const key = base.map[row[i]]; if (key) px[j * w + i] = E.ID[key]; } });
  sprites.push({ name, w, h, px: b64(px), solid: SOLID[name] || 0 });
}
for (const k of Object.keys(E.SPR)) add(k, E.SPR[k]);
add('lamp', E.lampSpr(58, true));
add('lampOff', E.lampSpr(58, false));
const TREE_SIZES = { s: [40, 48], m: [50, 58], l: [60, 68] }, BUSH_SIZES = { xs: [8, 4], s: [12, 6], m: [16, 7], l: [20, 9] };
['moss', 'leaf', 'ginkgo', 'blossom', 'fig'].forEach((style, si) => Object.entries(TREE_SIZES).forEach(([size, [w, h]], zi) => {
  for (let k = 0; k < 4; k++) add(`tree/${style}/${size}/${k}`, E.treeSpr(11 + k * 37 + zi * 101 + si * 7, w, h, style));
}));
['moss', 'leaf', 'flowers', 'fern'].forEach((style, si) => Object.entries(BUSH_SIZES).forEach(([size, [w, h]], zi) => {
  for (let k = 0; k < 4; k++) add(`bush/${style}/${size}/${k}`, E.bushSpr(5 + k * 29 + zi * 83 + si * 13, w, h, style));
}));

// ---- times, weathers, shading
const times = Object.keys(TIMES).map(name => { const t = TIMES[name]; return {
  name, label: t.name, sun: t.sun.map(r3), sunCol: t.sunCol.map(r3), amb: t.amb.map(r3), sky: t.sky, stars: t.stars || 0,
  fogKey: t.fogKey, lamps: t.lamps || 0, lit: t.lit || 0, far: t.far || [] }; });
const weathers = Object.keys(WEATHERS).map(name => { const w = WEATHERS[name]; return {
  name, label: w.name, fogA: w.fogA || 0, fogKd: w.fogKd || 1, amb: w.amb || 1, sun: w.sun || 1, wet: !!w.wet, snow: w.snow || 0 }; });
const s = look.shade;
const shade = { k: s.retro.k, bias: s.retro.bias, tint: s.retro.tint, aoK: s.aoK, aoMin: s.aoMin, light: s.light, fog: s.fog == null ? 1 : s.fog,
  dither: s.dither, sat: s.sat == null ? 1 : s.sat, edge: !!s.edge };

const out = { keys: E.KEYS, palettes: [palette], tiles, sprites, times, weathers, shade };
const file = path.join(root, 'Assets/Editor/City/MockData/room_kit.json');
fs.mkdirSync(path.dirname(file), { recursive: true });
fs.writeFileSync(file, JSON.stringify(out));
console.log(`wrote ${path.relative(root, file)}: ${tiles.length} tiles (${tiles.reduce((n, t) => n + t.variants.length, 0)} variants), ` +
  `${sprites.length} sprites, ${times.length} times, ${weathers.length} weathers`);
