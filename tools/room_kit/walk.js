// ---------- Walk it: the player's view of the current stretch ----------
// The whole stretch is one big frame at game scale (22.63 px/m), rendered by the worker in 384 px tiles on
// demand. Indoor rooms come in two variants per tile: closed (roof, full front walls) and open (cutaway).
// The page composes the 480x270 view each frame from tiles, then draws the actors, notes, veils and weather.
const WALK = { on: false, key: '', st: null, fr: null, T: 384, tiles: new Map(), queue: new Map(), busy: false, grid: null, p: null, cam: null, keys: {}, mouse: { x: 240, y: 135, down: false }, notes: [], foes: [], motes: [], engaged: -1, cleared: new Set(), veil: {}, cur: -1, from: -1, fade: 1, want: -1, dim: 0, inside: -1, last: 0, fireT: 0, dashT: 0, dashCd: 0, step: 0, focus: false, cues: { dissolve: true, darken: true, acoustics: true }, sound: false, close: false, indoor: [], tileRooms: new Map(), audio: null };
const SQ = Math.SQRT1_2, KZ = 2 * 9.6 / 18.1;
function wGen() { return Object.assign({}, genOpts()); }
function wKey() { return JSON.stringify([wGen(), timeOf(), weatherOf()]); }
// ---- walk map: floor height per 0.25 m cell, and who owns it (room i, connector -2 - k, nothing -1)
function buildGrid(st) {
  let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (const R of st.rooms) { x0 = Math.min(x0, R.x0); y0 = Math.min(y0, R.y0); x1 = Math.max(x1, R.x1); y1 = Math.max(y1, R.y1); }
  x0 -= 26; y0 -= 26; x1 += 20; y1 += 20; const cs = .25, nx = Math.ceil((x1 - x0) / cs), ny = Math.ceil((y1 - y0) / cs), h = new Float32Array(nx * ny).fill(NaN), own = new Int16Array(nx * ny).fill(-1);
  const each = (q, fn) => { const a = Math.max(0, Math.floor((q.x0 - x0) / cs)), b = Math.min(nx - 1, Math.floor((q.x1 - x0) / cs)), c = Math.max(0, Math.floor((q.y0 - y0) / cs)), d = Math.min(ny - 1, Math.floor((q.y1 - y0) / cs)); for (let j = c; j <= d; j++) for (let i = a; i <= b; i++) fn(i, j, x0 + (i + .5) * cs, y0 + (j + .5) * cs); };
  for (const P of st.plan || []) { if (!P.onLevel) continue; for (const q of P.parts) each(q, (i, j, x, y) => { if (P.building && x >= P.building.x0 && x <= P.building.x1 && y >= P.building.y0 && y <= P.building.y1) return; if (P.block && x >= P.block[0] && x <= P.block[2] && y >= P.block[1] && y <= P.block[3]) return; h[j * nx + i] = P.t; own[j * nx + i] = -1; }); }
  st.conns.forEach((c, k) => { const A = st.rooms[c.from], B = st.rooms[c.to], zc = Math.min(c.zFrom, c.zTo);
    const court = c.axis === 'x' ? { x0: A.x0 - c.g, x1: A.x0, y0: Math.max(A.y0, B.y0), y1: Math.min(A.y1, B.y1) } : { y0: A.y0 - c.g, y1: A.y0, x0: Math.max(A.x0, B.x0), x1: Math.min(A.x1, B.x1) };
    if (c.kind !== 'door' && c.kind !== 'alley') each(court, (i, j) => { h[j * nx + i] = zc; own[j * nx + i] = -2 - k; });
    each(c.stair, (i, j, x, y) => { const u = c.axis === 'x' ? A.x0 - x : A.y0 - y, t = Math.min(1, Math.max(0, u / c.g)); h[j * nx + i] = c.kind === 'alley' ? K.alleyZ(c, Math.min(c.g, Math.max(0, u))) : c.zFrom + (c.zTo - c.zFrom) * t; own[j * nx + i] = -2 - k; }); });
  for (const R of st.rooms) each({ x0: R.x0 + .12, y0: R.y0 + .12, x1: R.x1 - .12, y1: R.y1 - .12 }, (i, j, x, y) => { if (x < R.x0 + .1 || x > R.x1 - .1 || y < R.y0 + .1 || y > R.y1 - .1) return; const z = K.walkZ(R, x, y); if (z == null) { h[j * nx + i] = NaN; own[j * nx + i] = R.i; return; } h[j * nx + i] = z; own[j * nx + i] = R.i; });
  return { x0, y0, cs, nx, ny, h, own };
}
function cell(x, y) { const G = WALK.grid, i = Math.floor((x - G.x0) / G.cs), j = Math.floor((y - G.y0) / G.cs); return i < 0 || j < 0 || i >= G.nx || j >= G.ny ? -1 : j * G.nx + i; }
function hAt(x, y) { const c = cell(x, y); return c < 0 ? NaN : WALK.grid.h[c]; }
function ownAt(x, y) { const c = cell(x, y); return c < 0 ? -1 : WALK.grid.own[c]; }
// ---- the global frame (game scale)
function gproj(x, y, z) { const f = WALK.fr; return [f.ox + (x - y) * 16, f.oy + (x + y) * 9.6 - z * 18.1]; }
function roomScreenBox(R, h) { let a = 1e9, b = 1e9, c = -1e9, d = -1e9; for (const [x, y] of [[R.x0, R.y0], [R.x1, R.y0], [R.x0, R.y1], [R.x1, R.y1]]) for (const z of [R.z, R.z + h]) { const [X, Y] = gproj(x, y, z); a = Math.min(a, X); c = Math.max(c, X); b = Math.min(b, Y); d = Math.max(d, Y); } return [a, b, c, d]; }
// ---- start / restart
function walkStart() {
  const st = K.generate(wGen()); WALK.st = st; WALK.fr = SC.walkFrame(st); WALK.grid = buildGrid(st); WALK.key = wKey(); WALK.tiles.clear(); WALK.queue.clear();
  WALK.indoor = st.rooms.filter(R => K.TYPES[R.type].indoor && R.closable).map(R => R.i); WALK.tileRooms.clear(); WALK.shapes = {};
  for (const i of WALK.indoor) WALK.shapes[i] = { x0: st.rooms[i].x0, y0: st.rooms[i].y0, x1: st.rooms[i].x1, y1: st.rooms[i].y1, z: st.rooms[i].z, h: (st.rooms[i].roofH || 4) + .6 };
  st.conns.forEach((c, k) => { if (c.kind !== 'alley') return; const A = st.rooms[c.from], B = st.rooms[c.to], id = 1000 + k, lo = c.axis === 'x' ? Math.max(A.y0, B.y0) : Math.max(A.x0, B.x0), hi = c.axis === 'x' ? Math.min(A.y1, B.y1) : Math.min(A.x1, B.x1);
    WALK.shapes[id] = c.axis === 'x' ? { x0: A.x0 - c.g, x1: A.x0, y0: c.s, y1: hi, z: Math.min(c.zFrom, c.zTo), h: Math.abs(c.zTo - c.zFrom) + 7, alley: k } : { y0: A.y0 - c.g, y1: A.y0, x0: c.s, x1: hi, z: Math.min(c.zFrom, c.zTo), h: Math.abs(c.zTo - c.zFrom) + 7, alley: k }; WALK.indoor.push(id); });
  for (const i of WALK.indoor) { const [a, b, c, d] = roomScreenBox(WALK.shapes[i], WALK.shapes[i].h); for (let tj = Math.floor(b / WALK.T); tj <= Math.floor(d / WALK.T); tj++) for (let ti = Math.floor(a / WALK.T); ti <= Math.floor(c / WALK.T); ti++) { const k = ti + ',' + tj; if (!WALK.tileRooms.has(k)) WALK.tileRooms.set(k, []); WALK.tileRooms.get(k).push(i); } }
  const R0 = st.rooms[0], e = R0.entryPt || [(R0.x0 + R0.x1) / 2, R0.y1 - 1]; WALK.p = { x: e[0], y: e[1], z: hAt(e[0], e[1]) || R0.z, face: 1 };
  if (isNaN(WALK.p.z)) WALK.p.z = R0.z; const [sx, sy] = gproj(WALK.p.x, WALK.p.y, WALK.p.z); WALK.cam = { x: sx, y: sy };
  const HP = { e1: 8, e2: 4, e3: 3, e4: 4, mb1: 14 }; WALK.foes = st.spawns.map(s => ({ key: s.key, x: s.x, y: s.y, z: s.z, room: s.room, hp: HP[s.key] || 4, state: 'idle', t: 0, flash: 0, face: 0 }));
  WALK.notes = []; WALK.motes = []; WALK.engaged = -1; WALK.cleared = new Set(); WALK.veil = {}; WALK.cur = WALK.cues.dissolve ? -1 : -2; WALK.from = WALK.cur; WALK.fade = 1; WALK.inside = -1; WALK.dim = 0;
  hud('Click the view, then WASD to walk, hold the mouse to play, Space to dash, Z for the close view.');
}
// ---- tiles
function openSetKey(ti, tj, cur) { const rooms = WALK.tileRooms.get(ti + ',' + tj); if (!rooms) return ''; if (cur === -2) return rooms.join('.'); return rooms.includes(cur) ? String(cur) : ''; }
function tileFor(ti, tj, cur) { const k = ti + ',' + tj + '|' + openSetKey(ti, tj, cur); const t = WALK.tiles.get(k); if (t) { t.used = performance.now(); return t; } return null; }
function want(ti, tj, cur, pri) { if (ti < 0 || tj < 0 || ti * WALK.T >= WALK.fr.W || tj * WALK.T >= WALK.fr.H) return; const ok = openSetKey(ti, tj, cur), k = ti + ',' + tj + '|' + ok; if (WALK.tiles.has(k)) return; const q = WALK.queue.get(k); if (!q || q.pri > pri) WALK.queue.set(k, { ti, tj, open: ok ? ok.split('.').map(Number) : [], pri, k }); }
function pump() { if (WALK.busy || !WALK.queue.size) return; let best = null; for (const q of WALK.queue.values()) if (!best || q.pri < best.pri) best = q; WALK.queue.delete(best.k); WALK.busy = true; const key = WALK.key;
  render({ kind: 'tile', gen: wGen(), tx: best.ti * WALK.T, ty: best.tj * WALK.T, T: WALK.T, open: best.open, time: timeOf(), weather: weatherOf() }).then(m => { WALK.busy = false; if (key !== WALK.key) { pump(); return; }
    WALK.tiles.set(best.k, { px: new Uint32Array(m.px), dep: new Float32Array(m.dep), rid: new Uint8Array(m.rid), used: performance.now() });
    if (WALK.tiles.size > 56) { let old = null; for (const [k, t] of WALK.tiles) if (!old || t.used < old[1].used) old = [k, t]; WALK.tiles.delete(old[0]); } pump(); }).catch(() => { WALK.busy = false; pump(); }); }
// ---- input
function hud(t) { const el = $('walk-hud'); if (el && el.textContent !== t) el.textContent = t; }
window.addEventListener('keydown', e => { if (!WALK.on || !WALK.focus) return; const k = e.key.toLowerCase(); if (['w', 'a', 's', 'd', ' ', 'arrowup', 'arrowdown', 'arrowleft', 'arrowright'].includes(k)) e.preventDefault(); WALK.keys[k] = true; if (k === 'z') { WALK.close = !WALK.close; $('walk-close').checked = WALK.close; sizeWalk(); } if (k === 'r') walkStart(); });
window.addEventListener('keyup', e => { WALK.keys[e.key.toLowerCase()] = false; });
function wMouse(e) { const cv = $('walk-cv'), r = cv.getBoundingClientRect(); WALK.mouse.x = (e.clientX - r.left) / r.width * cv.width; WALK.mouse.y = (e.clientY - r.top) / r.height * cv.height; }
// ---- sound: plucked notes from a pentatonic line, a room reverb when you are inside, a chord when a room is released
const PENTA = [220, 261.63, 293.66, 329.63, 392, 440, 523.25, 587.33];
function audioOn() { if (!WALK.sound) return null; try { if (!WALK.audio) { const ac = new (window.AudioContext || window.webkitAudioContext)(), dry = ac.createGain(), wet = ac.createGain(), conv = ac.createConvolver(), len = ac.sampleRate * 1.6, ir = ac.createBuffer(2, len, ac.sampleRate);
    for (let ch = 0; ch < 2; ch++) { const d = ir.getChannelData(ch); for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 2.6); } conv.buffer = ir; dry.connect(ac.destination); wet.connect(conv); conv.connect(ac.destination); dry.gain.value = .9; wet.gain.value = .08; WALK.audio = { ac, dry, wet }; }
  if (WALK.audio.ac.state === 'suspended') WALK.audio.ac.resume(); return WALK.audio; } catch (e) { return null; } }
function pluck(f, vol) { const a = audioOn(); if (!a) return; const t = a.ac.currentTime, o = a.ac.createOscillator(), o2 = a.ac.createOscillator(), g = a.ac.createGain(); o.type = 'triangle'; o2.type = 'sine'; o.frequency.value = f; o2.frequency.value = f * 2; o.connect(g); o2.connect(g); g.connect(a.dry); g.connect(a.wet);
  g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(vol || .07, t + .01); g.gain.exponentialRampToValueAtTime(.001, t + .6); o.start(t); o2.start(t); o.stop(t + .65); o2.stop(t + .65); }
function reverbFor(inside) { const a = WALK.audio; if (!a) return; const t = a.ac.currentTime, w = inside && WALK.cues.acoustics ? (WALK.inside >= 1000 ? .3 : .55) : .08; a.wet.gain.cancelScheduledValues(t); a.wet.gain.linearRampToValueAtTime(w, t + .4); a.dry.gain.linearRampToValueAtTime(inside && WALK.cues.acoustics ? .7 : .9, t + .4); }
// ---- simulation
function tryMove(nx, ny) { const p = WALK.p, h = hAt(nx, ny); if (isNaN(h) || Math.abs(h - p.z) > .72) return false;
  if (WALK.engaged >= 0) { const o = ownAt(nx, ny), E = WALK.engaged; if (o !== E) { if (state.veils === 'off') { /* free */ } else if (state.veils === 'exit') { const ent = WALK.st.conns.findIndex(c => c.to === E); const c = WALK.st.conns[ent]; if (!(o === -2 - ent || (c && o === c.from))) return false; } else return false; } }
  p.x = nx; p.y = ny; return true; }
function simulate(dt, t) { const p = WALK.p, k = WALK.keys; let ix = (k.d || k.arrowright ? 1 : 0) - (k.a || k.arrowleft ? 1 : 0), iy = (k.w || k.arrowup ? 1 : 0) - (k.s || k.arrowdown ? 1 : 0);
  let dx = ix * SQ - iy * SQ, dy = -ix * SQ - iy * SQ; const L = Math.hypot(dx, dy); if (L > 0) { dx /= L; dy /= L; p.face = facing(dx, dy); }
  WALK.dashCd -= dt; if ((k[' '] || k.shift) && WALK.dashCd <= 0 && L > 0) { WALK.dashT = .16; WALK.dashCd = .55; }
  const sp = WALK.dashT > 0 ? 17 : 5.2; WALK.dashT -= dt; if (L > 0) { const steps = Math.ceil(sp * dt / .1); for (let s = 0; s < steps; s++) { const mx = dx * sp * dt / steps, my = dy * sp * dt / steps; if (!tryMove(p.x + mx, p.y + my)) { if (!tryMove(p.x + mx, p.y)) tryMove(p.x, p.y + my); } } }
  const hz = hAt(p.x, p.y); if (!isNaN(hz)) p.z += (hz - p.z) * Math.min(1, dt * 18);
  // which room are we in; entering a room with enemies closes its veils
  const o = ownAt(p.x, p.y), st = WALK.st; let inside = -1; if (o >= 0 && K.TYPES[st.rooms[o].type].indoor) inside = o; else if (o <= -2 && WALK.shapes[1000 - 2 - o]) inside = 1000 - 2 - o; if (inside !== WALK.inside) { WALK.inside = inside; reverbFor(inside >= 0); }
  if (o >= 0 && WALK.engaged < 0 && !WALK.cleared.has(o) && WALK.foes.some(f => f.room === o && f.state !== 'released')) { WALK.engaged = o; WALK.veil[o] = { a: 0, dir: 1 }; for (const f of WALK.foes) if (f.room === o) f.state = 'active'; }
  for (const id in WALK.veil) { const v = WALK.veil[id]; v.a = Math.max(0, Math.min(1, v.a + v.dir * dt / .5)); if (v.a === 0 && v.dir < 0) delete WALK.veil[id]; }
  // notes
  WALK.fireT -= dt; if (WALK.mouse.down && WALK.fireT <= 0) { WALK.fireT = .3; const [vx0, vy0] = viewOrigin(), gx = vx0 + WALK.mouse.x, gy = vy0 + WALK.mouse.y, zz = p.z, r = (gx - WALK.fr.ox) / 16, q = (gy - WALK.fr.oy + zz * 18.1) / 9.6, tx = (q + r) / 2, ty = (q - r) / 2; let ax = tx - p.x, ay = ty - p.y; const al = Math.hypot(ax, ay) || 1; ax /= al; ay /= al; p.face = facing(ax, ay);
    WALK.notes.push({ x: p.x + ax * .4, y: p.y + ay * .4, z: p.z + .55, dx: ax, dy: ay, d: 0, ph: t * 7 }); pluck(PENTA[WALK.step++ % PENTA.length] * (WALK.inside >= 0 ? 1 : 1), .06); }
  for (const n of WALK.notes) { const s = 11 * dt; n.x += n.dx * s; n.y += n.dy * s; n.d += s; const h = hAt(n.x, n.y); if (n.d > 9 || (!isNaN(h) && h > n.z - .2)) n.dead = true;
    for (const f of WALK.foes) { if (f.state === 'released' || n.dead) continue; const rr = f.key === 'e1' || f.key === 'mb1' ? 1.1 : .75; if (Math.hypot(f.x - n.x, f.y - n.y) < rr) { n.dead = true; f.hp--; f.flash = .12; if (f.state === 'idle') f.state = 'active'; if (f.hp <= 0) { f.state = 'released'; f.t = 0; for (let m = 0; m < 6; m++) WALK.motes.push({ x: f.x + (Math.random() - .5) * .8, y: f.y + (Math.random() - .5) * .8, z: f.z + .3, t: 0, life: 1.6 + Math.random() }); } } } }
  WALK.notes = WALK.notes.filter(n => !n.dead);
  // enemies drift toward you once their room has woken
  const SPD = { e3: 2.4, e2: 2.8, e1: 1, e4: 0, mb1: 1.1 };
  for (const f of WALK.foes) { f.flash = Math.max(0, f.flash - dt); if (f.state === 'released') { f.t += dt; continue; } if (f.state !== 'active') { f.face = facing(p.x - f.x, p.y - f.y); continue; }
    const vx = p.x - f.x, vy = p.y - f.y, d = Math.hypot(vx, vy); f.face = facing(vx, vy); if (d > 1.4 && SPD[f.key]) { const s = SPD[f.key] * dt * (f.key === 'e3' ? (Math.sin(t * 9 + f.x) > 0 ? 1.6 : .3) : 1), nx = f.x + vx / d * s, ny = f.y + vy / d * s, h = hAt(nx, ny); if (!isNaN(h) && ownAt(nx, ny) === f.room && Math.abs(h - f.z) < .8) { f.x = nx; f.y = ny; f.z = h; } } }
  for (const m of WALK.motes) { m.t += dt; m.z += dt * .6; } WALK.motes = WALK.motes.filter(m => m.t < m.life);
  if (WALK.engaged >= 0 && !WALK.foes.some(f => f.room === WALK.engaged && f.state !== 'released')) { const E = WALK.engaged; WALK.cleared.add(E); if (WALK.veil[E]) WALK.veil[E].dir = -1; WALK.engaged = -1; if (WALK.sound) [0, 2, 4].forEach((q, n) => setTimeout(() => pluck(PENTA[q] / 2, .08), n * 90)); }
  // building state: open the one you are in, or the one that would hide you
  let wantOpen = -1; if (WALK.cues.dissolve) { if (inside >= 0) wantOpen = inside; else { const [sx, sy] = gproj(p.x, p.y, p.z + .6); for (const i of WALK.indoor) { const R = WALK.shapes[i], [a, b, c, d] = roomScreenBox(R, R.h - .2); if (sx > a && sx < c && sy > b && sy < d && p.x + p.y < R.x1 + R.y1) { if (p.x < R.x0 + .2 || p.y < R.y0 + .2) { wantOpen = i; break; } } } } } else wantOpen = -2;
  WALK.want = wantOpen;
  const tgtDim = WALK.cues.darken && inside >= 0 && inside < 1000 ? 1 : 0; WALK.dim += (tgtDim - WALK.dim) * Math.min(1, dt * 5);
  // camera
  const [gx, gy] = gproj(p.x, p.y, p.z); WALK.cam.x += (gx - WALK.cam.x) * Math.min(1, dt * 7); WALK.cam.y += (gy - WALK.cam.y) * Math.min(1, dt * 7);
  // what we are in, for the panel
  const R = o >= 0 ? st.rooms[o] : null; hud(R ? (R.i + 1) + '. ' + K.TYPES[R.type].name + (K.TYPES[R.type].indoor ? ' (inside)' : '') + (WALK.engaged === o ? ' · veils closed: release the room' : WALK.cleared.has(o) ? ' · released' : '') : 'On the stairs');
}
function viewSize() { return WALK.close ? [320, 180] : [480, 270]; }
function viewOrigin() { const [VW, VH] = viewSize(), f = WALK.fr; return [Math.round(Math.max(0, Math.min(f.W - VW, WALK.cam.x - VW / 2))), Math.round(Math.max(0, Math.min(f.H - VH, WALK.cam.y - VH * .56)))]; }
// ---- drawing
const BG = 0xff121313 >>> 0, JADEC = [106, 167, 155], JADEH = [196, 240, 226], ROSEC = [196, 112, 143], ROSEH = [236, 170, 196];
let VU = null, VD = null, VR = null, VIMG = null;
function blendPx(u, i, c, a) { const p = u[i], r = p & 255, g = (p >> 8) & 255, b = (p >> 16) & 255; u[i] = (0xff000000 | ((b + (c[2] - b) * a) << 16) | ((g + (c[1] - g) * a) << 8) | (r + (c[0] - r) * a)) >>> 0; }
function walkDraw(t) {
  const [VW, VH] = viewSize(), [vx0, vy0] = viewOrigin(), T = WALK.T, n = VW * VH;
  if (!VU || VU.length !== n) { VIMG = new ImageData(VW, VH); VU = new Uint32Array(VIMG.data.buffer); VD = new Float32Array(n); VR = new Uint8Array(n); }
  // the building variant: switch once its tiles are ready, then dissolve across
  if (WALK.want !== WALK.cur && WALK.fade >= 1) { let ready = true; for (let tj = Math.floor(vy0 / T); tj <= Math.floor((vy0 + VH - 1) / T); tj++) for (let ti = Math.floor(vx0 / T); ti <= Math.floor((vx0 + VW - 1) / T); ti++) { if (!tileFor(ti, tj, WALK.want)) { ready = false; want(ti, tj, WALK.want, 0); } } if (ready) { WALK.from = WALK.cur; WALK.cur = WALK.want; WALK.fade = 0; } }
  WALK.fade = Math.min(1, WALK.fade + 1 / 60 / .35 * 1.6);
  let missing = 0;
  const qk = Math.floor(vx0 / 64) + ',' + Math.floor(vy0 / 64) + ',' + WALK.cur + ',' + WALK.tiles.size;
  if (qk !== WALK.qk) { WALK.qk = qk;
    for (let tj = Math.floor((vy0 - T) / T); tj <= Math.floor((vy0 + VH + T) / T); tj++) for (let ti = Math.floor((vx0 - T) / T); ti <= Math.floor((vx0 + VW + T) / T); ti++) { const inView = ti * T < vx0 + VW && (ti + 1) * T > vx0 && tj * T < vy0 + VH && (tj + 1) * T > vy0; const dc = Math.hypot((ti + .5) * T - (vx0 + VW / 2), (tj + .5) * T - (vy0 + VH / 2)); want(ti, tj, WALK.cur, inView ? dc : 2000 + dc); }
    for (const i of WALK.indoor) { const R = WALK.shapes[i]; if (Math.hypot((R.x0 + R.x1) / 2 - WALK.p.x, (R.y0 + R.y1) / 2 - WALK.p.y) < Math.max(R.x1 - R.x0, R.y1 - R.y0) / 2 + 7) for (let tj = Math.floor(vy0 / T); tj <= Math.floor((vy0 + VH) / T); tj++) for (let ti = Math.floor(vx0 / T); ti <= Math.floor((vx0 + VW) / T); ti++) want(ti, tj, i, 4000); } }
  pump();
  // resolve the few tiles under the view once, then copy rows
  const ti0 = Math.floor(vx0 / T), tj0 = Math.floor(vy0 / T), ti1 = Math.floor((vx0 + VW - 1) / T), tj1 = Math.floor((vy0 + VH - 1) / T), cw = ti1 - ti0 + 1, cur = [], frm = [];
  for (let tj = tj0; tj <= tj1; tj++) for (let ti = ti0; ti <= ti1; ti++) { const a = tileFor(ti, tj, WALK.cur) || tileFor(ti, tj, -1) || tileFor(ti, tj, -2); cur.push(a); frm.push(WALK.fade < 1 && WALK.from !== WALK.cur ? tileFor(ti, tj, WALK.from) : null); }
  const fading = WALK.fade < 1 && WALK.from !== WALK.cur;
  for (let y = 0; y < VH; y++) { const gy = vy0 + y, tj = Math.floor(gy / T), row = (tj - tj0) * cw, ly = (gy - tj * T) * T;
    for (let x = 0; x < VW; x++) { const gx = vx0 + x, ti = Math.floor(gx / T), c = row + ti - ti0, i = y * VW + x;
      let tl = cur[c]; if (fading && frm[c] && E3.bay(gx, gy) > WALK.fade) tl = frm[c];
      if (!tl) { VU[i] = BG; VD[i] = -1e9; VR[i] = 255; missing++; continue; } const k = ly + gx - ti * T; VU[i] = tl.px[k]; VD[i] = tl.dep[k]; VR[i] = tl.rid[k]; } }
  // the world outside an interior goes dark
  if (WALK.dim > .01 && WALK.inside >= 0) { const a = WALK.dim * .62, ins = WALK.inside; for (let i = 0; i < n; i++) { if (VR[i] === ins) continue; const p = VU[i], r = p & 255, g = (p >> 8) & 255, b = (p >> 16) & 255, l = r * .3 + g * .59 + b * .11, k = 1 - a; VU[i] = (0xff000000 | ((b * k + l * .25 * a) << 16) | ((g * k + l * .25 * a) << 8) | (r * k + l * .28 * a)) >>> 0; } }
  // actors, back to front, tested against the city's depth
  const P = WALK.p, list = [];
  for (const f of WALK.foes) { if (f.state === 'released' && f.t > 1) continue; const fr = SPR[f.key] && SPR[f.key][f.face]; if (fr) list.push({ x: f.x, y: f.y, z: f.z, fr, flash: f.flash, fade: f.state === 'released' ? 1 - f.t : 1 }); }
  const pf = SPR.player && SPR.player[P.face]; if (pf) list.push({ x: P.x, y: P.y, z: P.z, fr: pf, flash: 0, fade: 1, player: true });
  list.sort((p, q) => (p.x + p.y) - (q.x + q.y));
  for (const a of list) { const [gx, gy] = gproj(a.x, a.y, a.z), left = Math.round(gx) - vx0 - a.fr.ax, top = Math.round(gy) - vy0 - a.fr.ay, F = a.fr;
    for (let j = 0; j < F.h; j++) for (let i = 0; i < F.w; i++) { const s = (j * F.w + i) * 4; if (F.rgba[s + 3] < 128) continue; const px = left + i, py = top + j; if (px < 0 || py < 0 || px >= VW || py >= VH) continue; const idx = py * VW + px, d = a.x + a.y + (a.z + (F.ay - j) / 18.1) * KZ + .25;
      if (VD[idx] > d) { if (a.player && E3.bay(px, py) < .5) { VU[idx] = (0xff000000 | (155 << 16) | (167 << 8) | 106) >>> 0; } continue; } // the player shows through as a jade dither when hidden
      if (a.fade < 1 && E3.bay(px, py) > a.fade) continue;
      let r = F.rgba[s], g = F.rgba[s + 1], b = F.rgba[s + 2]; if (a.flash > 0) { r = 255; g = 236; b = 236; } VU[idx] = (0xff000000 | (b << 16) | (g << 8) | r) >>> 0; } }
  // released motes, notes, veils
  for (const m of WALK.motes) { const [gx, gy] = gproj(m.x, m.y, m.z), x = Math.round(gx) - vx0, y = Math.round(gy) - vy0; if (x >= 0 && y >= 0 && x < VW && y < VH) blendPx(VU, y * VW + x, [251, 224, 192], Math.sin(m.t / m.life * Math.PI) * .9); }
  for (const nt of WALK.notes) { for (let q = 0; q < 22; q++) { const back = q * .07, x = nt.x - nt.dx * back, y = nt.y - nt.dy * back, [gx, gy] = gproj(x, y, nt.z), px = Math.round(gx - vx0 + Math.sin(nt.ph + q * .9) * 1.6), py = Math.round(gy - vy0); if (px >= 0 && py >= 0 && px < VW && py < VH) blendPx(VU, py * VW + px, JADEC, .75 * (1 - q / 22)); }
    const [hx, hy] = gproj(nt.x, nt.y, nt.z); for (const [dx, dy] of [[0, 0], [1, 0], [0, 1], [1, 1], [-1, 0], [2, 0], [0, -1], [1, -1], [0, 2], [1, 2]]) { const px = Math.round(hx) - vx0 + dx, py = Math.round(hy) - vy0 + dy; if (px >= 0 && py >= 0 && px < VW && py < VH) blendPx(VU, py * VW + px, Math.abs(dx - .5) < 1 && Math.abs(dy - .5) < 1 ? JADEH : JADEC, 1); } }
  for (const id in WALK.veil) { const R = WALK.st.rooms[+id], v = WALK.veil[id]; for (const o of R.open.concat(R.veilSegs || [])) { if (state.veils === 'off') break; if (state.veils === 'exit' && o.edge === R.entryEdge) continue;
      for (let aa = o.a0; aa <= o.a1; aa += .06) { const [x, y] = o.edge === 'x0' ? [R.x0, aa] : o.edge === 'x1' ? [R.x1, aa] : o.edge === 'y0' ? [aa, R.y0] : [aa, R.y1], z = hAt(o.edge[0] === 'x' ? (o.edge === 'x0' ? R.x0 + .3 : R.x1 - .3) : x, o.edge[0] === 'y' ? (o.edge === 'y0' ? R.y0 + .3 : R.y1 - .3) : y), f = (aa - o.a0) / (o.a1 - o.a0), env = Math.sin(f * Math.PI);
        const [gx, gy] = gproj(x, y, isNaN(z) ? R.z : z), px = Math.round(gx) - vx0; if (px < 0 || px >= VW) continue;
        for (let hp = 0; hp < 47; hp++) { const py = Math.round(gy) - vy0 - hp; if (py < 0 || py >= VH) continue; const hh = hp / 47, wave = Math.sin(f * 18 + Math.sin(t * 2.1) * 2) * Math.sin(hh * 9 - t * 3.3), al = v.a * Math.min(1, env * (1 - hh * .8) * (.42 + .55 * Math.max(0, wave)) + (hp < 2 ? .5 : 0)); if (E3.bay(px, py) < al) blendPx(VU, py * VW + px, wave > .6 ? ROSEH : ROSEC, .7); } } } }
  weather(VU, { W: VW, H: VH, alb: VR.buffer }, t);
  if (state.value) toValue(VU);
  const cv = $('walk-cv'); if (cv.width !== VW) { cv.width = VW; cv.height = VH; sizeWalk(); } cv.getContext('2d').putImageData(VIMG, 0, 0);
  $('walk-busy').textContent = missing > VW * VH * .3 ? 'Rendering the city around you… (' + WALK.queue.size + ' tiles queued)' : WALK.queue.size ? 'Rendering ahead: ' + WALK.queue.size + ' tiles queued' : '';
}
function sizeWalk() { const cv = $('walk-cv'); if (!cv.width) return; const avail = cv.parentElement.clientWidth - 4, k = Math.max(1, Math.min(3, Math.floor(avail / cv.width))); cv.style.width = (avail < cv.width ? avail : cv.width * k) + 'px'; }
window.addEventListener('resize', () => { if (WALK.on) sizeWalk(); });
function walkLoop(ms) { requestAnimationFrame(walkLoop); if (WALK.on && !document.hidden) { const t = ms / 1000, dt = Math.min(.05, WALK.last ? t - WALK.last : 0); WALK.last = t; try { simulate(WALK.focus ? dt : 0, t); walkDraw(t); } catch (e) { /* keep the loop alive */ } } else WALK.last = 0; }
if (window.__noWorker) { window.__walkTeleport = (i, dx, dy) => { const R = WALK.st.rooms[i]; WALK.p.x = (R.x0 + R.x1) / 2 + (dx || 0); WALK.p.y = (R.y0 + R.y1) / 2 + (dy || 0); WALK.p.z = R.z; const g = gproj(WALK.p.x, WALK.p.y, WALK.p.z); WALK.cam.x = g[0]; WALK.cam.y = g[1]; return R.type; }; window.__walkConn = (k, f) => { const c = WALK.st.conns[k], A = WALK.st.rooms[c.from], u = c.g * (f == null ? .5 : f); WALK.p.x = c.axis === 'x' ? A.x0 - u : c.s + c.open / 2; WALK.p.y = c.axis === 'x' ? c.s + c.open / 2 : A.y0 - u; WALK.p.z = hAt(WALK.p.x, WALK.p.y); const g = gproj(WALK.p.x, WALK.p.y, WALK.p.z); WALK.cam.x = g[0]; WALK.cam.y = g[1]; return c.kind; }; window.__walkTick = () => { const t = performance.now() / 1000; simulate(0, t); walkDraw(t); }; }
function walkShow(on) { WALK.on = on; if (on) { if (WALK.key !== wKey() || !WALK.st) walkStart(); sizeWalk(); } }
(function wireWalk() { const cv = $('walk-cv'); cv.addEventListener('mousemove', wMouse); cv.addEventListener('mousedown', e => { cv.focus(); wMouse(e); WALK.mouse.down = true; audioOn(); e.preventDefault(); }); window.addEventListener('mouseup', () => { WALK.mouse.down = false; });
  cv.addEventListener('focus', () => { WALK.focus = true; $('walk-focus').hidden = true; }); cv.addEventListener('blur', () => { WALK.focus = false; WALK.keys = {}; WALK.mouse.down = false; $('walk-focus').hidden = false; });
  $('walk-focus').addEventListener('click', () => cv.focus());
  $('walk-restart').addEventListener('click', () => { walkStart(); cv.focus(); });
  for (const [id, key] of [['walk-dissolve', 'dissolve'], ['walk-darken', 'darken'], ['walk-acoustics', 'acoustics']]) $(id).addEventListener('change', e => { WALK.cues[key] = e.target.checked; if (key === 'dissolve') { WALK.cur = e.target.checked ? -1 : -2; WALK.from = WALK.cur; WALK.fade = 1; } if (key === 'acoustics') reverbFor(WALK.inside >= 0); });
  $('walk-sound').addEventListener('change', e => { WALK.sound = e.target.checked; if (WALK.sound) audioOn(); });
  $('walk-close').addEventListener('change', e => { WALK.close = e.target.checked; });
  requestAnimationFrame(walkLoop); })();
