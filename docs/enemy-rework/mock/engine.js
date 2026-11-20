// Concept renderer: rigid-part 3D models splatted onto the game's pixel grid and lit with the
// Mountain City palette ramps (same formula as docs/art-direction/mock/lookbook-engine.js).
// Space: X screen-right, Y depth (up-screen), Z height. Camera pitch 36.87 deg: depth draws at 0.6, height at 0.8.
(function (root) {
'use strict';
const HEX = {
 tw0:'#120e1c',tw1:'#1e1830',tw2:'#2d2442',tw3:'#433457',tw4:'#5e4a6e',tw5:'#7d6585',tw6:'#a08aa0',tw7:'#c7b3bd',
 br0:'#2a1d16',br1:'#4a3222',br2:'#6e4c2c',br3:'#94683a',br4:'#b98c4c',br5:'#d6b26a',br6:'#ecd79a',
 mo0:'#0f1a16',mo1:'#1a2b22',mo2:'#2a3f2e',mo3:'#3e5638',mo4:'#5a6f45',mo5:'#7f8a58',
 co0:'#24222a',co1:'#3a3740',co2:'#55505a',co3:'#726b72',co4:'#958c8e',co5:'#bbb0ab',
 ru0:'#3b1f1f',ru1:'#6a3428',ru2:'#9a5236',
 le0:'#3f6b4a',le1:'#5e8a55',le2:'#86ab68',le3:'#b6cf88',le4:'#e0e8b4',
 bl0:'#9b5a7a',bl1:'#c7809a',bl2:'#e6a9b7',bl3:'#f6d0d0',bl4:'#fdeee6',
 pa0:'#6f78a8',pa1:'#94a3c8',pa2:'#bccde0',pa3:'#e2e4ec',
 pe0:'#c0786a',pe1:'#e09f80',pe2:'#f2c39b',pe3:'#fbe0c0',
 ne0:'#c4708f',ne1:'#6aa79b',
 wr0:'#96303e',wr1:'#e2504c'};   // wr*: attack-warning red, added after review (rose blended into the upper-tier floors)
const KEYS = Object.keys(HEX), ID = {}; KEYS.forEach((k, i) => ID[k] = i);
const RGB = KEYS.map(k => { const n = parseInt(HEX[k].slice(1), 16); return [n >> 16 & 255, n >> 8 & 255, n & 255]; });
const RAMPN = { tw: 8, br: 7, mo: 6, co: 6, ru: 3, le: 5, bl: 5, pa: 4, pe: 4 };
const SH = new Uint8Array(64), LT = new Uint8Array(64);
for (let i = 0; i < 64; i++) { SH[i] = i; LT[i] = i; }
for (const r in RAMPN) for (let i = 0; i < RAMPN[r]; i++) { SH[ID[r + i]] = ID[r + Math.max(0, i - 1)]; LT[ID[r + i]] = ID[r + Math.min(RAMPN[r] - 1, i + 1)]; }
SH[ID.br0]=ID.tw0;SH[ID.mo0]=ID.tw0;SH[ID.co0]=ID.tw0;SH[ID.ru0]=ID.tw1;SH[ID.ne0]=ID.tw4;SH[ID.ne1]=ID.mo3;
LT[ID.ne0]=ID.tw7;LT[ID.ne1]=ID.mo5;LT[ID.ru2]=ID.br4;LT[ID.co5]=ID.tw7;LT[ID.mo5]=ID.br6;LT[ID.tw7]=ID.bl4;LT[ID.co0]=ID.co1;
SH[ID.le0]=ID.mo3;SH[ID.bl0]=ID.tw4;SH[ID.pa0]=ID.tw4;SH[ID.pe0]=ID.ru2;LT[ID.le4]=ID.pe3;LT[ID.pe3]=ID.bl4;
const BAY = [0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5].map(v => (v + .5) / 16);
function h3(a, b, c) { let h = Math.imul(a | 0, 374761393) ^ Math.imul(b | 0, 668265263) ^ Math.imul((c | 0) + 1, 1274126177); h = Math.imul(h ^ (h >>> 13), 1103515245); h ^= h >>> 16; return (h >>> 0) / 4294967296; }
function vn(x, y, s) { const xi = Math.floor(x), yi = Math.floor(y), xf = x - xi, yf = y - yi, a = h3(xi, yi, s), b = h3(xi + 1, yi, s), c = h3(xi, yi + 1, s), d = h3(xi + 1, yi + 1, s), u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf); return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v; }

// ---- materials: a palette entry (the "texel") plus how shiny it is ----
const MATS = [null], M = {};
function mat(name, key, spec, o) { M[name] = MATS.length; MATS.push(Object.assign({ id: ID[key], spec: spec || 0 }, o || {})); }
mat('BR', 'br4', 1); mat('BRD', 'br3', .7); mat('BRS', 'br2', .35); mat('VERD', 'mo4', .1);
mat('STEEL', 'co4', .9); mat('IRON', 'co2', .45); mat('DARK', 'tw1', 0); mat('VOID', 'tw0', 0, { emi: 1 });
mat('WOODR', 'ru1', .4); mat('WOODL', 'ru2', .3); mat('WOODB', 'br2', .2); mat('EBONY', 'tw2', .7);
mat('SKIN', 'pe2', 0); mat('STR', 'tw7', 0, { emi: 1 }); mat('STRD', 'tw5', 0, { emi: 1 });
mat('EYE', 'ne0', 0, { emi: 1 }); mat('GLOW', 'br6', 0, { emi: 1 }); mat('JADE', 'ne1', 0, { emi: 1 });
mat('IVORY', 'pe3', .3); mat('COAT', 'tw4', 0); mat('PANTS', 'tw2', 0); mat('FACE', 'pe1', 0); mat('HAIR', 'tw1', .3);
mat('BRP', 'br4', 1, { pat: .5 }); mat('BRDP', 'br3', .7, { pat: .6 }); mat('COPPER', 'ru2', .9); mat('SHOT', 'pa3', 0, { emi: 1 }); mat('SHOTR', 'wr1', 0, { emi: 1 });
mat('PUFF', 'pa3', 0, { emi: 1, fx: 1 }); mat('PUFFD', 'tw6', 0, { emi: 1, fx: 1 }); mat('SPARK', 'br6', 0, { emi: 1, fx: 1 });

// ---- tiers: ramp k / bias / tint, sun, ambient (lookbook values) and a floor to stand on ----
const TIERS = {
 silt:   { name: 'The Silt',      k: 1.7,  bias: -.2,  tint: .5,  sun: [.3, .38, .36],   amb: [.42, .44, .52], g: ['br1', 'br2', 'mo2', 'mo3'], gl: 'br0', moss: .52 },
 hotpot: { name: 'Hotpot Stairs', k: 1.7,  bias: .15,  tint: .55, sun: [1.0, .72, .5],   amb: [.4, .34, .52],  g: ['co2', 'co3', 'mo2', 'mo3'], gl: 'co1', moss: .55 },
 line2:  { name: 'Line 2',        k: 1.65, bias: -.1,  tint: .72, sun: [1.2, .64, .5],   amb: [.32, .35, .6],  g: ['co3', 'co4', 'le0', 'mo4'], gl: 'co2', moss: .66 },
 crown:  { name: 'Fog Crown',     k: 1.6,  bias: -.05, tint: .72, sun: [1.25, .66, .52], amb: [.32, .34, .6],  g: ['co4', 'tw6', 'le0', 'le1'], gl: 'co3', moss: .64 } };

// ---- light: one key light from the upper left, camera side ----
const Lx = -.5, Ly = -.45, Lz = .74, LUx = .669, LUy = -.743, LVx = .550, LVy = .495, LVz = .673;
const Hx = -.263, Hy = -.658, Hz = .705;   // half vector between light and camera

// ---- current stage + matrix stack ----
let W = 0, H = 0, D = 1, CX = 0, CY = 0, zb, mb, nxb, nyb, nzb, fb, lb, LN = 0, LO = 0;
let m0 = 1, m1 = 0, m2 = 0, m3 = 0, m4 = 0, m5 = 1, m6 = 0, m7 = 0, m8 = 0, m9 = 0, m10 = 1, m11 = 0, SC = 1;
const stk = [];
let cm = 1, ctwo = false, cdith = 1, cpat = 0;
const SP = .62;
function push() { stk.push(m0, m1, m2, m3, m4, m5, m6, m7, m8, m9, m10, m11, SC); }
function pop() { SC = stk.pop(); m11 = stk.pop(); m10 = stk.pop(); m9 = stk.pop(); m8 = stk.pop(); m7 = stk.pop(); m6 = stk.pop(); m5 = stk.pop(); m4 = stk.pop(); m3 = stk.pop(); m2 = stk.pop(); m1 = stk.pop(); m0 = stk.pop(); }
function T(x, y, z) { m3 += m0 * x + m1 * y + m2 * z; m7 += m4 * x + m5 * y + m6 * z; m11 += m8 * x + m9 * y + m10 * z; }
function RZ(a) { const c = Math.cos(a), s = Math.sin(a); let p, q; p = m0; q = m1; m0 = p * c + q * s; m1 = q * c - p * s; p = m4; q = m5; m4 = p * c + q * s; m5 = q * c - p * s; p = m8; q = m9; m8 = p * c + q * s; m9 = q * c - p * s; }
function RX(a) { const c = Math.cos(a), s = Math.sin(a); let p, q; p = m1; q = m2; m1 = p * c + q * s; m2 = q * c - p * s; p = m5; q = m6; m5 = p * c + q * s; m6 = q * c - p * s; p = m9; q = m10; m9 = p * c + q * s; m10 = q * c - p * s; }
function RY(a) { const c = Math.cos(a), s = Math.sin(a); let p, q; p = m0; q = m2; m0 = p * c - q * s; m2 = p * s + q * c; p = m4; q = m6; m4 = p * c - q * s; m6 = p * s + q * c; p = m8; q = m10; m8 = p * c - q * s; m10 = p * s + q * c; }
function S(k) { m0 *= k; m1 *= k; m2 *= k; m4 *= k; m5 *= k; m6 *= k; m8 *= k; m9 *= k; m10 *= k; SC *= k; }
function setMat(m, o) { cm = m; ctwo = !!(o && o.two); cdith = o && o.dith != null ? o.dith : 1; cpat = MATS[m].pat || 0; }

function P_(x, y, z, nx, ny, nz) {
  let NX = m0 * nx + m1 * ny + m2 * nz, NY = m4 * nx + m5 * ny + m6 * nz, NZ = m8 * nx + m9 * ny + m10 * nz, f = 0; const fc = -.8 * NY + .6 * NZ;
  if (fc < 0 && !ctwo && (cdith < 1 || NX * Lx + NY * Ly + NZ * Lz < 0)) return;
  const X = m0 * x + m1 * y + m2 * z + m3, Y = m4 * x + m5 * y + m6 * z + m7, Z = m8 * x + m9 * y + m10 * z + m11;
  const sx = Math.floor(CX + X * D), sy = Math.floor(CY - (Z * .8 + Y * .6) * D);
  if (cdith < 1) { if (sx < 0 || sy < 0 || sx >= W || sy >= H || BAY[((sy & 3) << 2) | (sx & 3)] >= cdith) return; }
  else {
    const iu = Math.floor((X * LUx + Y * LUy) * D + LO), iv = Math.floor((X * LVx + Y * LVy + Z * LVz) * D + LO);
    if (iu >= 0 && iv >= 0 && iu < LN && iv < LN) { const w = X * Lx + Y * Ly + Z * Lz, li = iv * LN + iu; if (w > lb[li]) lb[li] = w; }
    if (sx < 0 || sy < 0 || sx >= W || sy >= H) return;
  }
  const dep = Y * .8 - Z * .6, i = sy * W + sx; if (dep >= zb[i]) return;
  if (fc < 0) { if (!ctwo) return; NX = -NX; NY = -NY; NZ = -NZ; f = 1; }
  if (cpat) { const a = h3(Math.floor(x * 6 + 64), Math.floor(y * 6 + 64), Math.floor(z * 6 + 64)), b = h3(Math.floor(x * 12 + 64), Math.floor(y * 12 + 64), Math.floor(z * 12 + 95)), n = a * .6 + b * .4;
    if (n > 1.06 - cpat * .5 - (Z < .7 ? .1 : 0) - (NZ < -.2 * SC ? .1 : 0)) f |= 2; else if (b > .86) f |= 4; }
  const il = 1 / SC; zb[i] = dep; mb[i] = cm; nxb[i] = NX * il; nyb[i] = NY * il; nzb[i] = NZ * il; fb[i] = f;
}

// ---- primitives ----
const ringCache = new Map();
function ringTab(n) { let t = ringCache.get(n); if (!t) { t = new Float32Array(n * 2); for (let j = 0; j < n; j++) { t[j * 2] = Math.cos(j * 6.2831853 / n); t[j * 2 + 1] = Math.sin(j * 6.2831853 / n); } ringCache.set(n, t); } return t; }
function perp(tx, ty, tz) { let ax = 0, ay = 0, az = 0; const fx = Math.abs(tx), fy = Math.abs(ty), fz = Math.abs(tz); if (fx <= fy && fx <= fz) ax = 1; else if (fy <= fz) ay = 1; else az = 1;
  const ux = ty * az - tz * ay, uy = tz * ax - tx * az, uz = tx * ay - ty * ax, l = Math.hypot(ux, uy, uz); return [ux / l, uy / l, uz / l]; }
function smooth(P, R, n) { const o = [], r = [], m = P.length;
  for (let i = 0; i < m - 1; i++) { const p0 = P[Math.max(0, i - 1)], p1 = P[i], p2 = P[i + 1], p3 = P[Math.min(m - 1, i + 2)];
    for (let k = 0; k < n; k++) { const t = k / n, t2 = t * t, t3 = t2 * t, q = [];
      for (let c = 0; c < 3; c++) q.push(.5 * (2 * p1[c] + (-p0[c] + p2[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t2 + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * t3));
      o.push(q); r.push(R[i] + (R[i + 1] - R[i]) * t); } }
  o.push(P[m - 1]); r.push(R[m - 1]); return [o, r]; }
function capDisc(c, t, u, v, r, sgn) { const step = SP / (D * SC), n = Math.ceil(r / step);
  for (let a = -n; a <= n; a++) for (let b = -n; b <= n; b++) { const x = a * step, y = b * step; if (x * x + y * y > r * r) continue;
    P_(c[0] + u[0] * x + v[0] * y, c[1] + u[1] * x + v[1] * y, c[2] + u[2] * x + v[2] * y, t[0] * sgn, t[1] * sgn, t[2] * sgn); } }
// A circle swept along a path. R is one radius or one per point; o.n smooths the path, o.cap 1|2|3 closes the ends,
// o.two draws the inside as well (bells), o.closed joins the ends (rings).
function tube(P, R, m, o) {
  o = o || {}; let pts = P, rad = typeof R === 'number' ? P.map(() => R) : R;
  if (o.n) { const s = smooth(pts, rad, o.n); pts = s[0]; rad = s[1]; }
  const n = pts.length, tg = [], U = [], V = [];
  for (let i = 0; i < n; i++) { let a = pts[Math.max(0, i - 1)], b = pts[Math.min(n - 1, i + 1)]; if (o.closed && (i === 0 || i === n - 1)) { a = pts[n - 2]; b = pts[1]; }
    const x = b[0] - a[0], y = b[1] - a[1], z = b[2] - a[2], l = Math.hypot(x, y, z) || 1; tg.push([x / l, y / l, z / l]); }
  let u = perp(tg[0][0], tg[0][1], tg[0][2]);
  for (let i = 0; i < n; i++) { const t = tg[i], dp = u[0] * t[0] + u[1] * t[1] + u[2] * t[2]; const x = u[0] - t[0] * dp, y = u[1] - t[1] * dp, z = u[2] - t[2] * dp, l = Math.hypot(x, y, z);
    u = l < 1e-6 ? perp(t[0], t[1], t[2]) : [x / l, y / l, z / l]; U.push(u); V.push([t[1] * u[2] - t[2] * u[1], t[2] * u[0] - t[0] * u[2], t[0] * u[1] - t[1] * u[0]]); }
  setMat(m, o); const step = SP / (D * SC);
  for (let i = 0; i < n - 1; i++) { const a = pts[i], b = pts[i + 1], ra = rad[i], rb = rad[i + 1], L = Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]); if (L < 1e-9) continue;
    const slope = (rb - ra) / L, ns = Math.max(1, Math.ceil(Math.hypot(L, rb - ra) / step)), last = i === n - 2 ? ns + 1 : ns;
    const ua = U[i], ub = U[i + 1], va = V[i], vb = V[i + 1], ta = tg[i], tb = tg[i + 1];
    for (let k = 0; k < last; k++) { const f = k / ns, g = 1 - f, cx = a[0] * g + b[0] * f, cy = a[1] * g + b[1] * f, cz = a[2] * g + b[2] * f, r = ra * g + rb * f;
      const ux = ua[0] * g + ub[0] * f, uy = ua[1] * g + ub[1] * f, uz = ua[2] * g + ub[2] * f, vx = va[0] * g + vb[0] * f, vy = va[1] * g + vb[1] * f, vz = va[2] * g + vb[2] * f;
      const tx = (ta[0] * g + tb[0] * f) * slope, ty = (ta[1] * g + tb[1] * f) * slope, tz = (ta[2] * g + tb[2] * f) * slope;
      const nr = Math.max(6, Math.ceil(6.2831853 * r / step)), tab = ringTab(nr);
      for (let j = 0; j < nr; j++) { const c = tab[j * 2], s = tab[j * 2 + 1], dx = ux * c + vx * s, dy = uy * c + vy * s, dz = uz * c + vz * s;
        let nx = dx - tx, ny = dy - ty, nz = dz - tz; const il = 1 / Math.sqrt(nx * nx + ny * ny + nz * nz); P_(cx + dx * r, cy + dy * r, cz + dz * r, nx * il, ny * il, nz * il); } } }
  if (o.cap & 1) capDisc(pts[0], tg[0], U[0], V[0], rad[0], -1);
  if (o.cap & 2) capDisc(pts[n - 1], tg[n - 1], U[n - 1], V[n - 1], rad[n - 1], 1);
}
function ellip(rx, ry, rz, m, o) { setMat(m, o); const rm = Math.max(rx, ry, rz), step = SP / (D * SC), nl = Math.max(4, Math.ceil(Math.PI * rm / step));
  for (let i = 0; i <= nl; i++) { const th = Math.PI * i / nl, st = Math.sin(th), ct = Math.cos(th), nr = Math.max(1, Math.ceil(6.2831853 * rm * st / step)), tab = ringTab(nr);
    for (let j = 0; j < nr; j++) { const sx = st * tab[j * 2], sy = st * tab[j * 2 + 1]; let nx = sx / rx, ny = sy / ry, nz = ct / rz; const il = 1 / Math.sqrt(nx * nx + ny * ny + nz * nz); P_(sx * rx, sy * ry, ct * rz, nx * il, ny * il, nz * il); } } }
function ball(r, m, o) { ellip(r, r, r, m, o); }
function box(sx, sy, sz, m, o) { setMat(m, o); const step = SP / (D * SC), hx = sx / 2, hy = sy / 2, hz = sz / 2;
  const nx = Math.max(1, Math.ceil(sx / step)), ny = Math.max(1, Math.ceil(sy / step)), nz = Math.max(1, Math.ceil(sz / step));
  for (let i = 0; i <= nx; i++) for (let j = 0; j <= ny; j++) { const x = -hx + sx * i / nx, y = -hy + sy * j / ny; P_(x, y, hz, 0, 0, 1); P_(x, y, -hz, 0, 0, -1); }
  for (let i = 0; i <= nx; i++) for (let k = 0; k <= nz; k++) { const x = -hx + sx * i / nx, z = -hz + sz * k / nz; P_(x, hy, z, 0, 1, 0); P_(x, -hy, z, 0, -1, 0); }
  for (let j = 0; j <= ny; j++) for (let k = 0; k <= nz; k++) { const y = -hy + sy * j / ny, z = -hz + sz * k / nz; P_(hx, y, z, 1, 0, 0); P_(-hx, y, z, -1, 0, 0); } }
function disc(r, m, o) { setMat(m, Object.assign({ two: 1 }, o || {})); capDisc([0, 0, 0], [0, 0, 1], [1, 0, 0], [0, 1, 0], r, 1); }
function ring(R, r, m, o) { const n = Math.max(12, Math.ceil(R * 40)), pts = []; for (let i = 0; i <= n; i++) { const a = i / n * 6.2831853; pts.push([Math.cos(a) * R, Math.sin(a) * R, 0]); } tube(pts, r, m, Object.assign({ closed: 1 }, o || {})); }
function arc(R, r, a0, a1, m, o) { const n = Math.max(6, Math.ceil(R * 40 * Math.abs(a1 - a0) / 6.28)), pts = []; for (let i = 0; i <= n; i++) { const a = a0 + (a1 - a0) * i / n; pts.push([Math.cos(a) * R, Math.sin(a) * R, 0]); } tube(pts, r, m, o); }
// A horn bell along +z: throat r0 at z=0 flaring to r1 at z=len, with a rolled rim. Drawn inside and out.
// Same bell, but warp(cos, sin, s) -> [radius scale, shift along the axis] bends the wall and the rim (s = 0 throat .. 1 mouth).
function bellW(len, r0, r1, m, o) { const p = o.p || 2.5, wf = o.warp, step = SP / (D * SC); setMat(m, { two: 1 });
  for (let s = 0, last = false; !last; ) { if (s >= 1) { s = 1; last = true; } const r = r0 + (r1 - r0) * Math.pow(s, p), dr = (r1 - r0) * p * Math.pow(Math.max(s, .02), p - 1), slope = dr / len, il = 1 / Math.hypot(1, slope), nr = Math.max(8, Math.ceil(6.2831853 * r * 1.15 / step)), tab = ringTab(nr);
    for (let j = 0; j < nr; j++) { const c = tab[j * 2], sn = tab[j * 2 + 1], w = wf(c, sn, s); P_(c * r * w[0], sn * r * w[0], len * s + w[1], c * il, sn * il, -slope * il); }
    s += step * .85 / Math.hypot(len, dr); }
  const pts = []; for (let j = 0; j <= 44; j++) { const a = j / 44 * 6.2831853, c = Math.cos(a), sn = Math.sin(a), w = wf(c, sn, 1); pts.push([c * r1 * w[0], sn * r1 * w[0], len + w[1]]); }
  tube(pts, o.rim || Math.max(.012, r1 * .065), m, { closed: 1 }); }
function bell(len, r0, r1, m, o) { o = o || {}; if (o.warp) return bellW(len, r0, r1, m, o); const K = 14, pts = [], rad = [], p = o.p || 2.5;
  for (let k = 0; k <= K; k++) { const s = k / K; pts.push([0, 0, len * s]); rad.push(r0 + (r1 - r0) * Math.pow(s, p)); }
  tube(pts, rad, m, { two: 1 }); push(); T(0, 0, len); ring(r1, o.rim || Math.max(.012, r1 * .065), m); pop(); }
function wire(a, b, m, r) {
  if (r && r * D * SC >= .7) { tube([a, b], r, m); return; }
  setMat(m); const ax = m0 * a[0] + m1 * a[1] + m2 * a[2] + m3, ay = m4 * a[0] + m5 * a[1] + m6 * a[2] + m7, az = m8 * a[0] + m9 * a[1] + m10 * a[2] + m11;
  const bx = m0 * b[0] + m1 * b[1] + m2 * b[2] + m3, by = m4 * b[0] + m5 * b[1] + m6 * b[2] + m7, bz = m8 * b[0] + m9 * b[1] + m10 * b[2] + m11;
  const ns = Math.max(1, Math.ceil(Math.hypot(bx - ax, by - ay, bz - az) * D / .5));
  for (let k = 0; k <= ns; k++) { const f = k / ns, X = ax + (bx - ax) * f, Y = ay + (by - ay) * f, Z = az + (bz - az) * f;
    const iu = Math.floor((X * LUx + Y * LUy) * D + LO), iv = Math.floor((X * LVx + Y * LVy + Z * LVz) * D + LO);
    if (iu >= 0 && iv >= 0 && iu < LN && iv < LN) { const w = X * Lx + Y * Ly + Z * Lz, li = iv * LN + iu; if (w > lb[li]) lb[li] = w; }
    const sx = Math.floor(CX + X * D), sy = Math.floor(CY - (Z * .8 + Y * .6) * D); if (sx < 0 || sy < 0 || sx >= W || sy >= H) continue;
    const dep = Y * .8 - Z * .6 - .02, i = sy * W + sx; if (dep >= zb[i]) continue; zb[i] = dep; mb[i] = cm; nxb[i] = -.2; nyb[i] = -.5; nzb[i] = .84; fb[i] = 0; } }
function ik2(Hp, F, l1, l2, bend) { let dx = F[0] - Hp[0], dy = F[1] - Hp[1], dz = F[2] - Hp[2], Dd = Math.hypot(dx, dy, dz); const mx = l1 + l2 - 1e-3;
  if (Dd > mx) { const k = mx / Dd; dx *= k; dy *= k; dz *= k; Dd = mx; }
  const a = (l1 * l1 - l2 * l2 + Dd * Dd) / (2 * Dd), h = Math.sqrt(Math.max(0, l1 * l1 - a * a)), ux = dx / Dd, uy = dy / Dd, uz = dz / Dd;
  let bx = bend[0], by = bend[1], bz = bend[2]; const dp = bx * ux + by * uy + bz * uz; bx -= ux * dp; by -= uy * dp; bz -= uz * dp; const bl = Math.hypot(bx, by, bz) || 1;
  return { K: [Hp[0] + ux * a + bx / bl * h, Hp[1] + uy * a + by / bl * h, Hp[2] + uz * a + bz / bl * h], F: [Hp[0] + dx, Hp[1] + dy, Hp[2] + dz] }; }

// ---- stage: one low-resolution frame ----
function Stage(w, h, dens, oy, pad) {
  this.W = w; this.H = h; this.D = dens; this.cx = w / 2; this.cy = Math.round(h * (oy == null ? .6 : oy)); const n = w * h;
  this.zb = new Float32Array(n); this.mb = new Uint8Array(n); this.nx = new Float32Array(n); this.ny = new Float32Array(n); this.nz = new Float32Array(n); this.fb = new Uint8Array(n); this.eo = new Int8Array(n);
  const LR = Math.max(w / dens, h / (dens * .6)) * .5 + (pad == null ? 2.6 : pad); this.LN = Math.ceil(2 * LR * dens); this.LO = this.LN / 2; this.lb = new Float32Array(this.LN * this.LN);
  this.rgba = new Uint8ClampedArray(n * 4); this.tele = [];
}
Stage.prototype.begin = function () {
  W = this.W; H = this.H; D = this.D; CX = this.cx; CY = this.cy; zb = this.zb; mb = this.mb; nxb = this.nx; nyb = this.ny; nzb = this.nz; fb = this.fb; lb = this.lb; LN = this.LN; LO = this.LO;
  zb.fill(1e9); mb.fill(0); lb.fill(-1e9); this.tele.length = 0; stk.length = 0;
  m0 = 1; m1 = 0; m2 = 0; m3 = 0; m4 = 0; m5 = 1; m6 = 0; m7 = 0; m8 = 0; m9 = 0; m10 = 1; m11 = 0; SC = 1;
};
function groundTex(X, Y, Tr) { const gx = (X - Y) * .7071 + 64, gy = (X + Y) * .7071 + 64, tx = Math.floor(gx * 8), ty = Math.floor(gy * 8);
  const n = vn(gx * .7, gy * .7, 5) * .8 + vn(gx * 2.3, gy * 2.3, 8) * .2 + (h3(tx, ty, 9) - .5) * .16;
  if (n > Tr.moss) return ID[n > Tr.moss + .12 && h3(tx, ty, 3) < .55 ? Tr.g[3] : Tr.g[2]];
  if ((tx & 7) === 0 || (ty & 7) === 0) return ID[Tr.gl];
  const r = h3(tx >> 3, ty >> 3, 1), s = h3(tx, ty, 2); return ID[(r < .4) !== (s < .07) ? Tr.g[0] : Tr.g[1]]; }
function teleAt(tele, X, Y, px, py, ew) { // returns palette id or -1
  let out = -1; const b = BAY[((py & 3) << 2) | (px & 3)];
  for (let i = 0; i < tele.length; i++) { const t = tele[i];
    if (t.k === 'disc') { const dd = Math.hypot(X - t.x, Y - t.y); if (dd > t.r) continue; if (dd > t.r - ew) out = ID.wr1; else if (dd < t.r * t.f ? b < .5 : b < .14) out = ID.wr0; }
    else if (t.k === 'ring') { const dd = Math.hypot(X - t.x, Y - t.y); if (Math.abs(dd - t.r) < t.w && b < t.a) out = ID[t.c || 'tw7']; }
    else if (t.k === 'wedge') { const vx = X - t.x, vy = Y - t.y, dd = Math.hypot(vx, vy); if (dd > t.r || dd < .2) continue; const al = (vx * t.dx + vy * t.dy) / dd; if (al < t.cos) continue;
      const side = Math.abs(vx * t.dy - vy * t.dx); const edge = dd > t.r - ew || (al < t.cos + ew * .9 / Math.max(.4, dd)); if (edge) out = ID.wr1; else if (dd < t.r * t.f ? b < .5 : b < .14) out = ID.wr0; }
    else if (t.k === 'line') { const ex = t.x1 - t.x0, ey = t.y1 - t.y0, L2 = ex * ex + ey * ey, u = ((X - t.x0) * ex + (Y - t.y0) * ey) / L2; if (u < 0 || u > 1) continue;
      const dd = Math.abs((X - t.x0) * ey - (Y - t.y0) * ex) / Math.sqrt(L2); if (dd < t.w * .5 && (dd > t.w * .5 - ew * .7 ? true : (u < t.f ? b < .45 : b < .12))) out = dd > t.w * .5 - ew * .7 ? ID.wr1 : ID.wr0; }
    else if (t.k === 'dots') { for (let j = 0; j < t.pts.length; j++) { const q = t.pts[j]; if (Math.hypot(X - q[0], Y - q[1]) < t.r) { out = j / t.pts.length < t.f ? ID.wr1 : ID.wr0; break; } } } }
  return out; }
Stage.prototype.end = function (tier, o) {
  o = o || {}; const Tr = TIERS[tier] || TIERS.hotpot, w = this.W, h = this.H, d = this.D, rgba = this.rgba, eo = this.eo, tele = this.tele, outline = o.outline !== false;
  const cx = this.cx, cy = this.cy, sun = Tr.sun, amb = Tr.amb, k = Tr.k, bias = Tr.bias, tm = Tr.tint, edgeT = .1 + 2.2 / d, sb = .03 + 1.5 / d, ew = Math.max(1.3 / d, .05), ln = this.LN, lo = this.LO;
  for (let y = 0, i = 0; y < h; y++) for (let x = 0; x < w; x++, i++) { let e = 0; if (mb[i] && !MATS[mb[i]].fx) { const z = zb[i] - edgeT;
      if ((x > 0 && mb[i - 1] && zb[i - 1] < z) || (x < w - 1 && mb[i + 1] && zb[i + 1] < z) || (y > 0 && mb[i - w] && zb[i - w] < z) || (y < h - 1 && mb[i + w] && zb[i + w] < z)) e = -2; } eo[i] = e; }
  for (let y = 0, i = 0; y < h; y++) for (let x = 0; x < w; x++, i++) {
    const m = mb[i], o4 = i * 4; let id, NX = 0, NY = 0, NZ = 1, X, Y, Z, spec = 0, st0 = 0, inner = 0;
    if (!m) {
      if (outline && ((x > 0 && mb[i - 1] && !MATS[mb[i - 1]].fx) || (x < w - 1 && mb[i + 1] && !MATS[mb[i + 1]].fx) || (y > 0 && mb[i - w] && !MATS[mb[i - w]].fx) || (y < h - 1 && mb[i + w] && !MATS[mb[i + w]].fx))) {
        const c = RGB[ID.tw0]; rgba[o4] = c[0]; rgba[o4 + 1] = c[1]; rgba[o4 + 2] = c[2]; rgba[o4 + 3] = 255; continue; }
      X = (x + .5 - cx) / d; Y = (cy - y - .5) / (d * .6); Z = 0;
      const tl = tele.length ? teleAt(tele, X, Y, x, y, ew) : -1;
      if (tl >= 0) { const c = RGB[tl]; rgba[o4] = c[0]; rgba[o4 + 1] = c[1]; rgba[o4 + 2] = c[2]; rgba[o4 + 3] = 255; continue; }
      id = groundTex(X, Y, Tr);
    } else {
      const mt = MATS[m]; id = mt.id;
      if (mt.emi) { const c = RGB[id]; rgba[o4] = c[0]; rgba[o4 + 1] = c[1]; rgba[o4 + 2] = c[2]; rgba[o4 + 3] = 255; continue; }
      NX = nxb[i]; NY = nyb[i]; NZ = nzb[i]; spec = mt.spec; inner = fb[i] & 1; st0 = eo[i]; if (fb[i] & 2) { id = ID.mo3; spec = .1; st0++; } else if (fb[i] & 4) st0--;
      const s = (cy - y - .5) / d, dep = zb[i]; X = (x + .5 - cx) / d + NX * .04; Y = .6 * s + .8 * dep + NY * .04; Z = .8 * s - .6 * dep + NZ * .04;
    }
    let ndl = NX * Lx + NY * Ly + NZ * Lz, sh = 1;
    if (ndl > 0) { const u = (X * LUx + Y * LUy) * d + lo, v = (X * LVx + Y * LVy + Z * LVz) * d + lo, iu = Math.floor(u), iv = Math.floor(v);
      if (iu >= 1 && iv >= 1 && iu < ln - 1 && iv < ln - 1) { const wv = X * Lx + Y * Ly + Z * Lz + sb * (1 + 2.5 * (1 - ndl)); let c = 0;
        for (let dv = -1; dv <= 1; dv++) { const row = (iv + dv) * ln + iu; if (lb[row - 1] > wv) c++; if (lb[row] > wv) c++; if (lb[row + 1] > wv) c++; } sh = 1 - c / 9; } } else ndl = 0;
    const hemi = m ? .62 + .38 * NZ : 1, dif = ndl * sh * (inner ? .35 : 1) * (spec > .5 ? .9 : 1);
    let lr = amb[0] * hemi + sun[0] * dif, lg = amb[1] * hemi + sun[1] * dif, lbb = amb[2] * hemi + sun[2] * dif;
    if (m) { if (inner) { lr *= .5; lg *= .5; lbb *= .5; }
      else { if (spec > 0) { const nh = NX * Hx + NY * Hy + NZ * Hz; if (nh > 0) { const sp = Math.pow(nh, 26) * spec * 2.3 * (.2 + .8 * sh); lr += (sun[0] + amb[0] * .6) * sp; lg += (sun[1] + amb[1] * .6) * sp; lbb += (sun[2] + amb[2] * .6) * sp; } }
        const fr = 1 - Math.max(0, -.8 * NY + .6 * NZ), rim = fr * fr * fr * .5 * (.35 + .65 * Math.max(0, NZ)); lr += amb[0] * rim; lg += amb[1] * rim; lbb += amb[2] * rim; } }
    const lum = Math.max(.04, lr * .3 + lg * .5 + lbb * .2); let st = Math.floor(Math.log2(lum) * k + bias + BAY[((y & 3) << 2) | (x & 3)]) + st0; st = st < -5 ? -5 : st > 2 ? 2 : st;
    while (st < 0) { id = SH[id]; st++; } while (st > 0) { id = LT[id]; st--; }
    const c = RGB[id]; rgba[o4] = c[0] * (1 - tm + tm * lr / lum); rgba[o4 + 1] = c[1] * (1 - tm + tm * lg / lum); rgba[o4 + 2] = c[2] * (1 - tm + tm * lbb / lum); rgba[o4 + 3] = 255;
  }
  return rgba;
};

root.ENG = { HEX, ID, RGB, M, MATS, TIERS, BAY, h3, vn, Stage, push, pop, T, RX, RY, RZ, S, tube, ellip, ball, box, disc, ring, arc, bell, wire, ik2 };
})(typeof window !== 'undefined' ? window : globalThis);
