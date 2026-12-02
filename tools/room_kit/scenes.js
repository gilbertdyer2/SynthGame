// Turns a generated stretch into renderer scenes: the whole hillside at a small scale, or one room at game scale.
(function (root) {
'use strict';
const E3 = root.ENV3;
function sunFor(time) { return root.TIMES[time].sun; }
// indoor rooms carry two sets of boxes: closed (seen from outside) and open (the cutaway once inside)
function boxesFor(st, open) { return st.boxes.filter(b => !b.vis || (b.vis[0] === 'o' ? open.has(+b.vis.slice(1)) : !open.has(+b.vis.slice(1)))); }
function overview(st, opt) {
  opt = opt || {}; const ppm = opt.ppm || 6, k = ppm / 22.63, a = 16 * k, b = 9.6 * k, c = 18.1 * k;
  const zLow = Math.min(...st.rooms.map(R => R.z)) - 10;
  let mx = 1e9, Mx = -1e9, my = 1e9, My = -1e9;
  for (const R of st.rooms) for (const [x, y] of [[R.x0 - 8, R.y0 - 8], [R.x1 + 6, R.y1 + 6], [R.x0 - 8, R.y1 + 6], [R.x1 + 6, R.y0 - 8]]) for (const z of [R.z + 12, zLow]) { const X = (x - y) * a, Y = (x + y) * b - z * c; mx = Math.min(mx, X); Mx = Math.max(Mx, X); my = Math.min(my, Y); My = Math.max(My, Y); }
  const W = Math.ceil(Mx - mx) + 8, H = Math.ceil(My - my) + 8;
  const sprites = st.sprites.filter(s => s.k === 'tree' || s.k === 'bush').map(s => { const w = Math.max(3, Math.round((s.w || 12) * k * 1.15)), h = Math.max(3, Math.round((s.h || 6) * k * 1.15)); const base = s.k === 'tree' ? E3.treeSpr(s.seed || 3, w, h, s.style) : E3.bushSpr(s.seed || 2, w, h, s.style); return Object.assign({}, s, base, { k: 'custom', w, h }); });
  return { W, H, a, b, c, ox: Math.round(-mx + 4), oy: Math.round(-my + 4), tpm: 4, spx: 1, wpx: 1, boxes: boxesFor(st, new Set()), sprites, wires: [], lights: st.lights.map(l => Object.assign({}, l, { i: l.i * .8 })), sun: { dir: sunFor(opt.time || st.A.time) } };
}
function roomView(st, i, opt) {
  opt = opt || {}; const R = st.rooms[i], W = opt.W || 480, H = opt.H || 270, cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2, z = R.zTop != null ? (R.z + R.zTop) / 2 : R.z;
  return { W, H, a: 16, b: 9.6, c: 18.1, ox: Math.round(W / 2 - (cx - cy) * 16), oy: Math.round(H * .55 - (cx + cy) * 9.6 + z * 18.1), tpm: 8, spx: 1, wpx: 1, boxes: boxesFor(st, new Set(R.indoor || st.A && root.ROOMKIT.TYPES[R.type].indoor ? [i] : [])), sprites: st.sprites, wires: st.wires, lights: st.lights, sun: { dir: sunFor(opt.time || st.A.time) } };
}
function walkFrame(st) { let mx = 1e9, Mx = -1e9, my = 1e9, My = -1e9;
  for (const R of st.rooms) for (const [x, y] of [[R.x0 - 14, R.y0 - 14], [R.x1 + 10, R.y1 + 10], [R.x0 - 14, R.y1 + 10], [R.x1 + 10, R.y0 - 14]]) for (const z of [R.z + 14, R.z - 12]) { const X = (x - y) * 16, Y = (x + y) * 9.6 - z * 18.1; mx = Math.min(mx, X); Mx = Math.max(Mx, X); my = Math.min(my, Y); My = Math.max(My, Y); }
  const W = Math.ceil((Mx - mx) / 4) * 4 + 8, H = Math.ceil((My - my) / 4) * 4 + 8; return { W, H, ox: Math.round(-mx / 4) * 4 + 4, oy: Math.round(-my / 4) * 4 + 4 }; }
function tileScene(st, fr, tx, ty, T, open, time) { return { W: T, H: T, a: 16, b: 9.6, c: 18.1, ox: fr.ox - tx, oy: fr.oy - ty, tpm: 8, spx: 1, wpx: 1, boxes: boxesFor(st, open), sprites: st.sprites, wires: st.wires, lights: st.lights, sun: { dir: sunFor(time || st.A.time) } }; }
// one render request (from the page or its worker): generate (cached), build the scene, trace, shade
const cache = { key: null, st: null };
function renderMsg(m) {
  const K = root.ROOMKIT, key = JSON.stringify(m.gen); if (cache.key !== key) { cache.key = key; cache.st = K.generate(m.gen); }
  const st = cache.st; E3.buildTiles(m.gen.detail == null ? 2 : m.gen.detail);
  const time = m.time || st.A.time, weather = m.weather || st.A.weather, T = root.TIMES[time], Wt = root.WEATHERS[weather];
  const room = m.room == null ? (st.focus || 0) : m.room;
  const fr = m.kind === 'tile' ? walkFrame(st) : null, open = new Set(m.open || []);
  const S = m.kind === 'overview' ? overview(st, { ppm: m.ppm || 6, time }) : m.kind === 'tile' ? tileScene(st, fr, m.tx, m.ty, m.T, open, time) : roomView(st, room, { time, W: m.W, H: m.H });
  const G = E3.geom(S), L = root.LOOKS.stone; E3.setPalette(L.palette);
  const fog = root.fogFor(T, Wt, E3.RGBF, E3.ID);
  if (m.kind === 'overview') { fog.d0 = 1e9; fog.kd = 0; fog.a = -.15 + (Wt.fogA || 0); fog.kz = .045; fog.z = Math.min(...st.rooms.map(R => R.z)) - 2; }
  else if (m.kind === 'tile') { const R = st.rooms[m.near || 0]; fog.d0 = 1e9; fog.kd = 0; fog.a = -.3 + (Wt.fogA || 0) * .5; fog.kz = .05; fog.z = Math.min(...st.rooms.map(Q => Q.z)) - 1; void R; }
  else { const R = st.rooms[room]; fog.d0 = R.x1 + R.y1 + 6; fog.z = R.z - .6; fog.a = -.3 + (Wt.fogA || 0) * .5; }
  const blobs = m.kind === 'room' ? st.spawns.filter(s => s.room === room).map(s => ({ x: s.x, y: s.y, z: s.z, r: s.key === 'e1' ? .95 : s.key === 'mb1' ? 1.25 : .4 })) : null;
  const offs = m.kind === 'tile' ? { px0: m.tx, py0: m.ty, skyPx: fr.H } : {};
  const E = { amb: T.amb.map(v => v * (Wt.amb || 1)), sunCol: T.sunCol.map(v => v * (Wt.sun || 1)), lights: S.lights, sky: T.sky, stars: T.stars, wet: Wt.wet, snow: Wt.snow, fog, blobs, far: m.kind === 'room' ? root.farCity(S, T.far, T.lit, time === 'night') : null }; Object.assign(E, offs);
  const out = new Uint32Array(S.W * S.H); E3.shade(G, S, L.shade, E, out);
  if (m.kind === 'tile') { // which room each pixel belongs to, so the page can darken the world outside an interior
    const rid = new Uint8Array(S.W * S.H).fill(255), F = G.F; for (let i = 0; i < rid.length; i++) { if (F.alb[i] === 255) continue; const x = F.wx[i], y = F.wy[i], z = F.wz[i]; for (const R of st.rooms) if (x >= R.x0 - .05 && x <= R.x1 + .05 && y >= R.y0 - .05 && y <= R.y1 + .05 && z > R.z - .9 && z < R.z + (R.roofH || 3) + .5) { rid[i] = R.i; break; } }
    return { id: m.id, W: S.W, H: S.H, tx: m.tx, ty: m.ty, key: m.key, px: out.buffer, dep: G.F.dep.buffer, rid: rid.buffer }; }
  return { id: m.id, W: S.W, H: S.H, ox: S.ox, oy: S.oy, a: S.a, b: S.b, c: S.c, px: out.buffer, dep: G.F.dep.buffer, alb: G.F.alb.buffer };
}
root.SCENES = { overview, roomView, renderMsg, walkFrame, boxesFor };
})(typeof window !== 'undefined' ? window : globalThis);
