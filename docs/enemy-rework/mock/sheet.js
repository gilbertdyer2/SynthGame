// Renders stills of the concept models to PNG (this is how ../plates/ was made).
// usage: node sheet.js <out.png> study [e1,e2,e3,e4,mb1]          four cells per enemy: idle front, idle back, move, damage stage 2
//        node sheet.js <out.png> action <enemy>:<attack> <t1,t2,..>  frames of an attack at game resolution, t in seconds into the loop
//        node sheet.js <out.png> lineup                             everyone at game resolution in three room lights
// env: TIER=silt|hotpot|line2|crown, OUTLINE=0, DENS=33.94 (close view) for action
const zlib = require('zlib'), fs = require('fs'), path = require('path');
require(path.join(__dirname, 'engine.js')); require(path.join(__dirname, 'models.js'));
const { Stage } = globalThis.ENG, EN = globalThis.EN;
function png(w, h, rgba) { const raw = Buffer.alloc((w * 4 + 1) * h); for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; Buffer.from(rgba.buffer, y * w * 4, w * 4).copy(raw, y * (w * 4 + 1) + 1); }
  const crcT = []; for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; crcT[n] = c >>> 0; }
  const crc = b => { let c = 0xffffffff; for (const v of b) c = crcT[(c ^ v) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; };
  const chunk = (t, d) => { const l = Buffer.alloc(4); l.writeUInt32BE(d.length); const td = Buffer.concat([Buffer.from(t), d]); const c = Buffer.alloc(4); c.writeUInt32BE(crc(td)); return Buffer.concat([l, td, c]); };
  const ih = Buffer.alloc(13); ih.writeUInt32BE(w, 0); ih.writeUInt32BE(h, 4); ih[8] = 8; ih[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]); }
function sheet(cells, cols, z) { const cw = Math.max(...cells.map(c => c.W)), ch = Math.max(...cells.map(c => c.H)), rows = Math.ceil(cells.length / cols), W = cols * (cw * z + 4), H = rows * (ch * z + 4), out = new Uint8ClampedArray(W * H * 4);
  for (let i = 3; i < out.length; i += 4) out[i] = 255;
  cells.forEach((c, n) => { const ox = (n % cols) * (cw * z + 4) + 2, oy = Math.floor(n / cols) * (ch * z + 4) + 2;
    for (let y = 0; y < c.H * z; y++) for (let x = 0; x < c.W * z; x++) { const s = (Math.floor(y / z) * c.W + Math.floor(x / z)) * 4, d = ((oy + y) * W + ox + x) * 4; out[d] = c.rgba[s]; out[d + 1] = c.rgba[s + 1]; out[d + 2] = c.rgba[s + 2]; } });
  return png(W, H, out); }
const STUDY = { e1: [56, .86], e2: [78, .9], e3: [150, .8], e4: [72, .88], mb1: [46, .86] };
const [out, mode, a1, a2] = process.argv.slice(2), tier = process.env.TIER || 'hotpot';
const cells = []; let cols = 4, z = 2; const t0 = Date.now();
function snap(S) { cells.push({ W: S.W, H: S.H, rgba: S.end(tier, { outline: process.env.OUTLINE !== '0' }).slice() }); }
if (mode === 'study') { const keys = a1 ? a1.split(',') : Object.keys(STUDY); cols = 4;
  for (const k of keys) { const S = new Stage(180, 200, STUDY[k][0], STUDY[k][1]);
    EN.study(S, k, 'idle', 0, .3, Math.PI + .5); snap(S); EN.study(S, k, 'idle', 0, .3, -.6); snap(S); EN.study(S, k, 'move', 0, .35, Math.PI - .9); snap(S); EN.study(S, k, 'idle', 2, .3, Math.PI + .5); snap(S); } }
else if (mode === 'action') { const dens = +(process.env.DENS || 22.63); cols = 4; z = 3; const S = new Stage(240, 135, dens, .6), times = a2.split(',').map(Number);
  for (const tt of times) { EN.action(S, a1.split(':')[0], a1.split(':')[1], tt); snap(S); } }
else if (mode === 'lineup') { cols = 1; z = 4; const S = new Stage(300, 104, 22.63, .78); EN.lineup(S, .3); snap(S); for (const tr of ['silt', 'line2']) { EN.lineup(S, .3); cells.push({ W: S.W, H: S.H, rgba: S.end(tr, {}).slice() }); } }
fs.writeFileSync(out, sheet(cells, cols, z)); console.log(out, cells.length, 'cells', Date.now() - t0, 'ms');
