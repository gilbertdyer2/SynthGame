#!/usr/bin/env node
// Exports the lookbook mock (docs/art-direction/mock/lookbook-engine.js: palette, tile
// generators, sprites and the eight scenes) as JSON for the Unity importer
// (SynthGame > City > Import Lookbook Mock). Run from the repo root:
//   node tools/city_mock/export.js
// The engine file is the <script id="engine"> block of the v3 lookbook artifact, unmodified.
const fs = require('fs'), path = require('path');
const root = path.resolve(__dirname, '../..');
const src = fs.readFileSync(path.join(root, 'docs/art-direction/mock/lookbook-engine.js'), 'utf8');
const E = new Function(src + `;return {HEX,KEYS,ID,SH,LT,EMI,RAMP_INFO,TILES,SPR,ISO3,PLAZAS,PLAZA_COPY,
  treeSpr,bushSpr,antennaSpr,lampSpr,hoopSpr,clothSpr,wirePoint,NONE};`)();

const b64 = a => Buffer.from(a).toString('base64');
const r3 = v => Math.round(v * 1000) / 1000;

const palette = {
  keys: E.KEYS, hex: E.KEYS.map(k => E.HEX[k]),
  sh: E.KEYS.map((k, i) => E.SH[i]), lt: E.KEYS.map((k, i) => E.LT[i]), emi: E.KEYS.map((k, i) => E.EMI[i]),
  ramps: E.RAMP_INFO.map(r => ({ name: r.name, note: r.note, keys: r.keys })),
};
const tiles = Object.keys(E.TILES).map(name => ({ name, variants: E.TILES[name].map(v => b64(v)) }));

// ---- sprites: every instance resolves to a pixel grid of palette indices; equal grids share a def
const spriteDefs = [], spriteByKey = new Map();
function resolveSprite(s) {
  let base, name;
  if (s.k === 'tree') { const st = s.style || 'moss', w = s.w || 26, h = s.h || 30, seed = s.seed || 3; base = E.treeSpr(seed, w, h, st); name = `tree/${st} ${w}x${h} #${seed}`; }
  else if (s.k === 'bush') { const st = s.style || 'moss', w = s.w || 12, h = s.h || 6, seed = s.seed || 2; base = E.bushSpr(seed, w, h, st); name = `bush/${st} ${w}x${h} #${seed}`; }
  else if (s.k === 'antenna') { base = E.antennaSpr(s.h); name = `prop/antenna ${s.h || 40}`; }
  else if (s.k === 'lamp') { base = E.lampSpr(s.h); name = `prop/lamp ${s.h || 36}`; }
  else if (s.k === 'hoop') { base = E.hoopSpr(); name = 'prop/hoop'; }
  else if (s.k === 'cloth') { base = E.clothSpr(s.seed || 1); name = `prop/cloth #${s.seed || 1}`; }
  else { base = E.SPR[s.k]; name = 'prop/' + s.k; }
  if (!base) throw new Error('unknown sprite ' + s.k);
  const rows = base.rows, h = rows.length, w = Math.max(...rows.map(r => r.length)), px = new Uint8Array(w * h).fill(255);
  rows.forEach((row, j) => { for (let i = 0; i < row.length; i++) { const key = base.map[row[i]]; if (key) px[j * w + i] = E.ID[key]; } });
  const key = w + 'x' + h + ':' + b64(px);
  if (!spriteByKey.has(key)) {
    let unique = name, n = 2; while (spriteDefs.some(d => d.name === unique)) unique = name + ' v' + n++;
    spriteByKey.set(key, unique); spriteDefs.push({ name: unique, w, h, px: b64(px) });
  }
  return spriteByKey.get(key);
}

const ACTORS = new Set(['player', 'grunt', 'flyer']);
function exportScene(S) {
  const boxes = S.boxes.map(B => {
    let top = B.top || '';
    if (top === 'water') top = (B.seam !== undefined && B.seam >= B.x1) ? 'waterY' : 'waterG';
    return { x0: r3(B.x0), y0: r3(B.y0), z0: r3(B.z0), x1: r3(B.x1), y1: r3(B.y1), z1: r3(B.z1), top, sx: B.sx || '', sy: B.sy || '',
      seed: B.seed === undefined ? -1 : B.seed, vines: B.vines || 0, flood: B.flood === undefined ? -1 : B.flood, noShadow: !!B.noShadow, dark: !!B.dark };
  });
  const sprites = [], actors = [];
  const add = (s, x, y, z, top) => sprites.push({ sprite: resolveSprite(s), kind: s.k, x: r3(x), y: r3(y), z: r3(z), anchorTop: !!top, shadow: s.shadow || 0 });
  for (const s of S.sprites) {
    if (s.skip) continue;
    if (ACTORS.has(s.k)) { actors.push({ kind: s.k, x: r3(s.x), y: r3(s.y), z: r3(s.z) }); continue; }
    add(s, s.x, s.y, s.z, s.hang);
  }
  const wires = (S.wires || []).map((w, wi) => {
    (w.hang || []).forEach((hg, j) => { const [x, y, z] = E.wirePoint(w, hg.s); add(hg.k === 'cloth' ? { k: 'cloth', seed: j * 7 + (w.seed || 1) } : { k: hg.k }, x, y, z, true); });
    const [p, q] = w.pts; return { x0: p[0], y0: p[1], z0: p[2], x1: q[0], y1: q[1], z1: q[2], sag: w.sag || 0, c: w.c || 'tw0' };
  });
  const lights = S.lights.map(L => ({ x: r3(L.x), y: r3(L.y), z: r3(L.z), r: r3(L.c[0]), g: r3(L.c[1]), b: r3(L.c[2]), intensity: L.i, radius: L.r, flicker: !!L.flick }));
  const fx = S.fx || {}, plan = S.plan;
  const copy = E.PLAZA_COPY[S.id];
  return {
    id: S.id, name: copy ? copy.name : '', retroK: S.retro.k, retroBias: S.retro.bias, retroTint: S.retro.tint, aoK: S.aoK || .42, aoMin: S.aoMin || .28,
    sunDir: S.sun.dir, sunCol: S.sun.col, amb: S.amb,
    fogC: S.fog.c.map(r3), fogA: S.fog.a, fogZ: S.fog.z, fogKz: S.fog.kz, fogD0: S.fog.d0, fogKd: S.fog.kd, fogMax: S.fog.max,
    bgStops: (S.bg.stops || []).map(([t, hex]) => ({ t, hex })),
    mistC: fx.mist ? fx.mist.c : '', mistA: fx.mist ? fx.mist.a : 0,
    parts: (fx.parts || []).map(p => ({ kind: p.kind, n: p.n, c: p.c, box: p.box })),
    boxes, sprites, wires, lights, actors,
    hasPlan: !!plan,
    planSize: plan ? plan.size : [0, 0],
    entries: plan ? plan.entries.map(([x, y, label]) => ({ x, y, label })) : [],
    spawns: plan ? plan.spawns.map(([x, y]) => ({ x, y })) : [],
    planPlayer: plan ? plan.player : [0, 0],
    notes: plan ? plan.notes : [],
  };
}

const scenes = [...E.ISO3, ...E.PLAZAS].map(exportScene);
const out = { palette, tiles, sprites: spriteDefs, scenes };
const file = path.join(root, 'Assets/Editor/City/MockData/city_mock.json');
fs.mkdirSync(path.dirname(file), { recursive: true });
fs.writeFileSync(file, JSON.stringify(out));
console.log(`wrote ${path.relative(root, file)}: ${tiles.length} tiles, ${spriteDefs.length} sprites, ${scenes.length} scenes (` +
  scenes.map(s => `${s.id}:${s.boxes.length}b/${s.sprites.length}s`).join(' ') + ')');
