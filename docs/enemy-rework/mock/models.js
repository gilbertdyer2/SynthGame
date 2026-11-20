// The five enemies as rigid parts (tubes, bells, valves), their poses, and the attack vignettes.
// Model space: +y forward, +x the model's right, +z up, origin on the ground.
(function (root) {
'use strict';
const E = root.ENG, { M, push, pop, T, RX, RY, RZ, S, tube, ellip, ball, box, disc, ring, arc, bell, wire, ik2, h3 } = E;
const TAU = 6.2831853, PI = Math.PI;
const cl = (v, a, b) => v < a ? a : v > b ? b : v, seg = (t, a, b) => cl((t - a) / (b - a), 0, 1), sm = x => x * x * (3 - 2 * x), ss = (t, a, b) => sm(seg(t, a, b)), lerp = (a, b, f) => a + (b - a) * f;
const yawTo = (fx, fy) => Math.atan2(-fx, fy);
const frame = t => Math.floor(t * 12 + 1e-6);
const jit = (t, s) => h3(frame(t), s, 7) - .5;
function place(x, y, yaw, fn, z) { push(); T(x, y, z || 0); RZ(yaw); fn(); pop(); }
function puff(x, y, z, r, a, m) { push(); T(x, y, z); ball(r, m || M.PUFF, { dith: a }); pop(); }
function valve(r, h, v, body, o) { // casing along +z from 0, stem and pearl button on top; v 0 = up, 1 = pressed
  tube([[0, 0, 0], [0, 0, h]], r, body, { cap: 3 }); if (o && o.stump) return;
  const top = h + r * 1.5 * (1 - v) + r * .4; tube([[0, 0, h], [0, 0, top]], r * .32, M.STEEL); push(); T(0, 0, top); ellip(r * .8, r * .8, r * .35, M.IVORY); pop(); }

// ---------- E-3 cornet: an inverted U of two bells hinged at the top, valve block for a face ----------
function cornet(p) {
  const Hh = .64, aL = p.aL || 0, aR = p.aR || 0, jz = Hh * Math.max(Math.cos(aL), Math.cos(aR)) + (p.hop || 0);
  push(); T(0, 0, jz); RX(p.pitch || 0);
  push(); RY(PI / 2); T(0, 0, -.075); tube([[0, 0, 0], [0, 0, .15]], .047, M.STEEL, { cap: 3 }); pop();
  for (const s of [-1, 1]) { push(); RX(s < 0 ? aL : aR);
    tube([[s * .05, 0, 0], [s * .17, 0, -.01], [s * .235, 0, -.12], [s * .24, 0, -.3]], [.029, .03, .033, .036], M.BR, { n: 5 });
    push(); T(s * .24, 0, -.3); RX(PI); bell(.34, .036, .145, M.BR, { p: 2.5 }); pop(); pop(); }
  push(); T(0, 0, -.08); RX(-(p.pitch || 0) * .6 + (p.sway || 0));
  for (let i = -1; i <= 1; i++) { push(); T(i * .078, 0, -.26); valve(.034, .2, p.v ? p.v[i + 1] : 0, M.BRD); pop(); }
  tube([[-.12, 0, -.09], [.12, 0, -.09]], .02, M.BR); tube([[-.12, 0, -.24], [.12, 0, -.24]], .02, M.BR);
  tube([[-.078, -.03, -.1], [-.078, -.11, -.1], [-.078, -.11, -.23], [-.078, -.03, -.23]], .015, M.BR, { n: 4 });
  for (const s of [-1, 1]) { push(); T(s * .078, .036, -.13); ball(.037, M.STEEL); T(0, .024, 0); ball(.021, M.EYE); pop(); }
  tube([[0, -.03, -.2], [0, -.15, -.22], [0, -.27, -.13], [0, -.32, 0]], .016, M.BRD, { n: 5 });
  push(); T(0, -.32, 0); RX(.3); tube([[0, 0, 0], [0, 0, .07]], [.015, .042], M.STEEL, { two: 1 }); pop();
  pop(); pop();
}

// ---------- E-1 sousaphone stomper ----------
// the head bell's rim sags a little at the top, lower on one side: a faint brow
const brow = (c, sn, s) => { const top = Math.max(0, -sn), w = top * top * s * s * s * (1 + .45 * c); return [1 - .12 * w, .075 * w]; };
function ferrule(R, a, r) { push(); RZ(a); T(R, 0, 0); RX(PI / 2); ring(r, r * .2, M.STEEL); pop(); }
function tuba(p) {
  const st = p.stage || 0, hz = .6 + (p.hip || 0), jz = p.jump || 0;
  push(); T(0, 0, jz);
  for (let i = 0; i < 2; i++) { const s = i ? 1 : -1, lift = (i ? p.liftR : p.liftL) || 0, fy = (i ? p.fwdR : p.fwdL) || 0, F = [s * .5, fy, lift];
    push(); T(F[0], F[1], F[2] + .3); RX(PI); bell(.3, .13, .31, M.BRDP, { p: 2.1 }); pop();
    const Hp = [s * .38, 0, hz + .14], A = [F[0], F[1], F[2] + .27], mid = [lerp(A[0], Hp[0], .55), lerp(A[1], Hp[1], .55), lerp(A[2], Hp[2], .55)];
    tube([Hp, A], .075, M.STEEL); tube([A, mid], .135, M.BRP, { cap: 2 });
    push(); T(mid[0], mid[1], mid[2]); ring(.138, .026, M.STEEL); pop(); push(); T(A[0], A[1], A[2] + .05); ring(.14, .024, M.BRD); pop(); }
  push(); T(0, 0, hz); RY(p.roll || 0); RX(p.pitch || 0);
  push(); T(0, 0, .34); ellip(.55, .46, .4, M.BRDP); pop();
  for (let k = 0; k < 10; k++) { const a = k * TAU / 10 + .2; push(); T(Math.cos(a) * .555, Math.sin(a) * .465, .345); ball(.03, M.STEEL); pop(); }
  push(); T(0, 0, .2); ring(.6, .085, M.BRP); for (let k = 0; k < 5; k++) ferrule(.6, k * TAU / 5 + .5, .094); pop();
  push(); T(0, .02, .48); RX(.12); ring(.55, .075, M.BRP); for (let k = 0; k < 4; k++) ferrule(.55, k * TAU / 4 + 1.1, .084); pop();
  for (let i = 0; i < 4; i++) { if (st >= 1 && i === 3) continue; const x = -.24 + i * .16; push(); T(x, .5, .2); valve(.055, .3, p.v ? p.v[i] : 0, M.BR); pop();
    tube([[x - .03, .53, .22], [x - .03, .61, .1], [x - .03, .61, -.04], [x - .03, .5, -.1]], .026, M.BRD, { n: 4 }); }
  tube([[-.3, .5, .38], [.3, .5, .38]], .028, M.BRD);
  push(); T(0, -.06, .62); RY(.42); RX(.2); if (st < 2) ring(.74, .115, M.BRP); else arc(.74, .115, 1.0, 4.9, M.BRP, { cap: 3 });
  for (const a of [.2, 1.5, 2.6, 3.7, 4.7]) if (st < 2 || (a > 1.1 && a < 4.8)) ferrule(.74, a, .126); pop();
  for (const s of [-1, 1]) { push(); T(s * .8, 0, .72); RX((p.armSw || 0) * s + (p.armUp || 0)); ball(.16, M.BRDP);
    tube([[0, 0, 0], [s * .06, 0, -.42]], .095, M.BRP); push(); T(s * .03, 0, -.21); ring(.1, .022, M.STEEL); pop();
    tube([[s * .02, -.1, -.06], [s * .05, -.14, -.22], [s * .06, -.09, -.38]], .028, M.BRD, { n: 3 });
    if (!(st >= 1 && s < 0)) { push(); T(s * .06, 0, -.42); RX(PI); bell(.27, .09, .21, M.BRP, { p: 2 }); pop(); } pop(); }
  // back horn (the air blast): stowed leaning back, clear of the head's gooseneck
  push(); tube([[0, -.36, .38], [0, -.58, .44], [0, -.66, .62]], .09, M.BRDP, { n: 4 }); T(0, -.66, .62); RX(p.hornTilt == null ? .55 : p.hornTilt); push(); T(0, 0, .03); ring(.098, .024, M.STEEL); pop();
  S(1 + (p.hornPulse || 0)); bell(.36, .09, .29, M.BRDP, { p: 2.2 });
  if (p.hornGlow) { push(); T(0, 0, .17); disc(.15, M.EYE); pop(); } pop();
  // gooseneck and the blank bell head
  tube([[0, -.28, .6], [0, -.36, .88], [0, -.26, 1.08], [0, -.1, 1.14]], .12, M.BRP, { n: 6 });
  push(); T(0, -.1, 1.14); if (st >= 2) RY(.3); RX(-(PI / 2 - (.5 + (p.nod || 0)))); push(); T(0, 0, .02); ring(.128, .026, M.STEEL); pop();
  bell(.5, .12, st >= 2 ? .5 : .56, M.BRP, { p: 2.3, rim: .034, warp: brow }); push(); T(0, 0, .1); disc(.15, M.VOID); pop(); pop();
  pop(); pop();
}

// ---------- E-2 nyatiti flyer: bowl body, two lyre arms and a split yoke; the string fans are the wings ----------
const yokeZ = x => .96 - .17 * Math.pow(Math.abs(x) / .86, 2);
function nyatiti(p) {
  const st = p.stage || 0, fl = p.flap || 0, fr = p.fr || 0;
  push(); RY(p.roll || 0); RX(p.tilt == null ? .55 : p.tilt);
  ellip(.25, .19, .23, M.WOODR); push(); T(0, .1, 0); ellip(.215, .07, .2, M.SKIN); pop();
  for (const s of [-1, 1]) { push(); T(s * .09, .155, -.045); ellip(.062, .03, .066, M.DARK); T(0, .022, -.004); ball(.027, M.EYE); pop(); }
  push(); T(0, .16, .1); box(.19, .03, .03, M.WOODB); pop();
  for (const s of [-1, 1]) { const broken = st >= 2 && s > 0, xe = broken ? .44 : .03;
    push(); T(s * .12, 0, .08); RY(s * fl); RZ(-s * (p.sweep == null ? .28 : p.sweep)); T(-s * .12, 0, -.08);
    tube([[s * .14, 0, .1], [s * .82, 0, yokeZ(.82) - .02]], [.036, .026], M.WOODB);
    push(); T(s * .86, 0, yokeZ(.86)); ball(.046, M.WOODR); pop();
    const yk = []; for (let k = 0; k <= 6; k++) { const x = lerp(.86, xe, k / 6); yk.push([s * x, 0, yokeZ(x)]); } tube(yk, .028, M.WOODR, { cap: 2 }); if (!broken) { push(); T(s * .03, 0, .96); ball(.038, M.STEEL); pop(); }
    for (let i = 0; i < 7; i++) { const x = lerp(.13, .76, i / 6), top = [s * x, .02, yokeZ(x)], bot = [s * (.02 + .012 * i), .18, .1], cut = (st >= 1 && s > 0 && (i === 2 || i === 4 || i === 5)) || (broken && x < .46);
      if (cut) { if (!broken || x >= .46) wire(top, [top[0] + s * .05, .05, top[2] - .22], M.STRD); } else wire(top, bot, (i + fr) % 2 ? M.STR : M.STRD); }
    pop(); }
  for (const s of [-1, 1]) { if (st >= 2 && s < 0) continue; const c = p.claw || 0;
    push(); T(s * .15, .1, -.16); RZ(-s * .25); RX(lerp(-.5, 1.25, c)); push(); T(0, 0, -.09); box(.065, .07, .18, M.EBONY); pop();
    T(0, 0, -.18); RX(lerp(2.3, .25, c)); tube([[0, 0, 0], [0, 0, -.42]], [.026, .016], M.WOODB); wire([0, .035, -.02], [0, .035, -.4], M.STR);
    T(0, 0, -.42); tube([[0, 0, 0], [0, .035, -.045], [0, .09, -.03]], [.015, .013, .005], M.STEEL, { n: 3 }); pop(); }
  pop();
}

// ---------- E-4 bassoon shooter on clarinet legs ----------
function bassoon(p) {
  const st = p.stage || 0, hipZ = .84 - (p.crouch || 0) + (p.hop || 0), lit = p.lit || 0;
  for (let i = 0; i < 2; i++) { const s = i ? 1 : -1, lift = ((i ? p.liftR : p.liftL) || 0) + (p.hop || 0), fy = (i ? p.fwdR : p.fwdL) || 0;
    const k = ik2([s * .07, 0, hipZ], [s * .2, fy, lift + .1], .32, .5, [s, .25, .3]), F = k.F;
    tube([[s * .07, 0, hipZ], k.K], [.014, .038], M.EBONY); push(); T(k.K[0], k.K[1], k.K[2]); ball(.045, M.STEEL); pop();
    tube([k.K, F], .04, M.EBONY); const mid = [lerp(k.K[0], F[0], .5), lerp(k.K[1], F[1], .5), lerp(k.K[2], F[2], .5)]; push(); T(mid[0], mid[1], mid[2]); ball(.047, M.STEEL); pop();
    push(); T(F[0], F[1], F[2]); RX(PI); bell(.1, .04, .095, M.EBONY, { p: 1.8, rim: .012 }); pop(); }
  push(); T(0, 0, hipZ); RX(p.lean || 0); RY(p.roll || 0);
  tube([[0, 0, -.03], [0, 0, .26]], .105, M.WOODR, { cap: 1 }); push(); T(0, 0, 0); ring(.105, .018, M.STEEL); pop();
  const topZ = 1.2; tube([[0, 0, .2], [0, 0, topZ]], .08, M.WOODR, { cap: 2 });
  for (const z of [.27, .62, 1.0]) { push(); T(0, 0, z); ring(.083, .014, M.STEEL); pop(); }
  if (st < 2) tube([[0, -.1, .22], [0, -.1, .86]], .052, M.WOODL, { cap: 2 });
  if (st < 1) { push(); T(0, 0, 1.2); tube([[0, 0, 0], [0, 0, .2]], [.08, .1], M.WOODR, { two: 1 }); T(0, 0, .2); ring(.102, .018, M.IVORY); T(0, 0, -.05); disc(.086, M.VOID); pop(); }
  else { push(); T(0, 0, topZ + .005); disc(.06, M.VOID); pop(); }
  // mouth tube, bocal, the line of tone holes
  push(); T(0, .06, .9); RX(-PI / 2 + .06); S(1 + (p.mouthPulse || 0)); tube([[0, 0, 0], [0, 0, .34]], [.045, .055], M.WOODL, { two: 1 }); T(0, 0, .34); ring(.057, .013, M.STEEL); T(0, 0, -.06); disc(.045, M.VOID); pop();
  if (st < 2) { tube([[0, .07, .78], [0, .2, .76], [0, .29, .66], [0, .31, .54]], [.014, .012, .011, .01], M.STEEL, { n: 4 }); push(); T(0, .31, .5); box(.03, .012, .08, M.IVORY); pop(); }
  push(); T(0, .074, 1.07); box(.07, .02, .26, M.STEEL); pop();
  for (let i = 0; i < 4; i++) { const z = .98 + i * .06; push(); T(0, .082, z); ball(.026, i < lit ? M.EYE : M.DARK); pop(); }
  if (st < 2) { tube([[.086, 0, .3], [.086, 0, .9]], .009, M.STEEL); for (const z of [.4, .56, .74]) { push(); T(.096, .02, z); ellip(.02, .03, .03, M.STEEL); pop(); } }
  pop();
}

// ---------- MB-1 trombone-arm mech ----------
const MK = 1.15, SHX = 1.08;    // overall size; how far each arm pivot sits from the centre line
function bigValve(r, h, v, stump) { // head valve: fat casing with collars and a wide flat cap, as in the sketch
  tube([[0, 0, 0], [0, 0, h]], r, M.BR, { cap: 3 });
  push(); T(0, 0, h * .2); ring(r * 1.02, r * .13, M.BRD); pop(); push(); T(0, 0, h - r * .12); ring(r * 1.04, r * .16, M.STEEL); pop();
  if (stump) { tube([[0, 0, h], [r * .6, r * .3, h + r * .9]], r * .3, M.STEEL); return; }
  const top = h + r * .35 + r * 1.3 * (1 - v); tube([[0, 0, h], [0, 0, top]], r * .34, M.STEEL);
  push(); T(0, 0, top); tube([[0, 0, 0], [0, 0, r * .34]], r * 1.24, M.STEEL, { cap: 3 }); T(0, 0, r * .34); ellip(r * .82, r * .82, r * .2, M.IVORY); pop(); }
function mechArm(s, a) {
  push(); T(s * .98, 0, .45);
  // shoulder: a rotary-valve cap bolted into the bell mouth, with a stop lever; the arm hangs from a pinned yoke
  tube([[-s * .22, 0, 0], [s * .02, 0, 0]], .2, M.STEEL, { cap: 3 });
  for (let k = 0; k < 6; k++) { const b = k * TAU / 6 + .3; push(); T(s * .03, Math.cos(b) * .145, Math.sin(b) * .145); ball(.034, M.BRD); pop(); }
  tube([[s * .02, 0, 0], [s * .1, 0, 0]], .09, M.BRD, { cap: 3 });
  tube([[0, -.1, .14], [s * .02, -.24, .3]], .02, M.STEEL); push(); T(s * .02, -.24, .3); ball(.045, M.IVORY); pop();
  T(s * .1, 0, 0); RY(-s * (a.out || 0)); RX(a.raise || 0);
  box(.14, .2, .2, M.BRD); tube([[0, -.14, 0], [0, .14, 0]], .05, M.STEEL, { cap: 3 }); tube([[0, 0, -.05], [0, 0, -.22]], .06, M.BRD);
  const e = (a.ext || 0) * .5, sh = a.shot || 0;
  for (const o of [-.085, .085]) { tube([[o, 0, -.14], [o, 0, -1.0]], .045, M.BR, { cap: 2 }); for (const z of [-.17, -.97]) { push(); T(o, 0, z); ring(.05, .017, M.STEEL); pop(); }
    tube([[o, 0, -.6 - e], [o, 0, -1.3 - e]], .028, M.STEEL); }
  for (const z of [-.22, -.58, -.93]) tube([[-.085, 0, z], [.085, 0, z]], .022, M.BRD);
  tube([[0, -.07, -.24], [0, -.07, -.9]], .02, M.BRD);
  tube([[0, -.07, -.3], [0, -.18, -.36], [0, -.18, -.5], [0, -.07, -.56]], .024, M.BR, { n: 4 });
  push(); T(.085, .05, -.58); ball(.03, M.IVORY); pop();
  if (sh > .06) { const n = Math.ceil(sh / .12); for (let k = 0; k < n; k++) { push(); T(0, 0, -1.3 - e - (k + .5) * sh / n); if (k % 2) box(.08, .03, .1, M.IRON); else box(.03, .08, .1, M.IRON); pop(); } }
  push(); T(0, 0, -1.3 - e - sh);
  tube([[-.085, 0, 0], [-.085, 0, -.07], [0, 0, -.14], [.085, 0, -.07], [.085, 0, 0]], .028, M.STEEL, { n: 4 });
  T(0, 0, -.3); box(.3, .28, .28, M.BR); push(); T(0, 0, .16); ring(.1, .03, M.STEEL); pop();
  tube([[-.09, -.14, .08], [-.09, -.215, 0], [.09, -.215, 0], [.09, -.14, .08]], .028, M.BRD, { n: 4 });
  for (let i = -1; i <= 1; i++) { push(); T(i * .095, 0, -.14); RX(PI); tube([[0, 0, 0], [0, 0, .07]], .042, M.BRD, { cap: 2 }); T(0, 0, .085); ellip(.037, .037, .022, M.IVORY); pop(); }
  pop(); pop();
}
function mech(p) {
  const st = p.stage || 0, hipZ = 1.05 + (p.bob || 0);
  push(); S(MK);
  for (let i = 0; i < 2; i++) { const s = i ? 1 : -1, lift = (i ? p.liftR : p.liftL) || 0, fy = (i ? p.fwdR : p.fwdL) || 0, H = [s * .4, 0, hipZ];
    const k = ik2(H, [s * .52, fy, lift + .3], .52, .5, [s * .25, 1, .15]), F = k.F, K = k.K;
    for (const o of [-.06, .06]) tube([[H[0] + o, H[1], H[2]], [K[0] + o, K[1], K[2]]], .058, M.BR);      // thigh: a pair of slide tubes and a thin line behind
    tube([[H[0], H[1] - .08, H[2] - .04], [K[0], K[1] - .09, K[2] + .05]], .026, M.BRD);
    push(); T(K[0], K[1], K[2]); tube([[-.13, 0, 0], [.13, 0, 0]], .105, M.STEEL, { cap: 3 }); for (const o of [-.14, .14]) { push(); T(o, 0, 0); ball(.04, M.IVORY); pop(); } pop();
    tube([K, F], [.065, .08], M.BRD); tube([[K[0], K[1] + .09, K[2] - .08], [F[0], F[1] + .1, F[2] + .06]], .026, M.BR);
    const md = [lerp(K[0], F[0], .55), lerp(K[1], F[1], .55), lerp(K[2], F[2], .55)]; push(); T(md[0], md[1], md[2]); ring(.085, .02, M.STEEL); pop();
    push(); T(F[0], F[1], F[2]); ring(.1, .026, M.STEEL); RX(PI); bell(.3, .085, .3, M.COPPER, { p: 2.1, rim: .024 }); pop(); }     // feet: copper-brass bells, mouth down
  tube([[-.5, 0, hipZ + .08], [.5, 0, hipZ + .08]], .17, M.BRS, { cap: 3 }); for (const x of [-.22, .22]) { push(); T(x, 0, hipZ + .08); RY(PI / 2); ring(.176, .024, M.STEEL); pop(); }
  tube([[-.3, .15, hipZ + .1], [-.3, .27, hipZ + .02], [.3, .27, hipZ + .02], [.3, .15, hipZ + .1]], .035, M.BR, { n: 4 });
  push(); T(0, 0, hipZ + .2); tube([[0, 0, 0], [0, 0, .5]], .25, M.IRON); for (let i = 0; i < 3; i++) { push(); T(0, 0, .12 + i * .14); ring(.33, .07, i % 2 ? M.BRD : M.BR); pop(); } pop();
  push(); T(0, 0, hipZ + .72); RZ(p.turret || 0); RY(p.roll || 0); RX(p.pitch || 0);
  // torso: eight parallel tubes round a dark core, joined end to end by crooks like one long wrapped horn
  const NB = 8, RB = .29, rb = .112, gone = k => (st >= 1 && (k === 1 || k === 2)) || (st >= 2 && (k === 5 || k === 6));
  tube([[-.62, 0, .45], [.62, 0, .45]], .2, M.BRS, { cap: 3 });
  for (let k = 0; k < NB; k++) { if (gone(k)) continue; const b = (k + .5) / NB * TAU; tube([[-.68, Math.cos(b) * RB, .45 + Math.sin(b) * RB], [.68, Math.cos(b) * RB, .45 + Math.sin(b) * RB]], rb, k % 2 ? M.BRD : M.BR, { cap: 3 }); }
  for (let k = 0; k < NB; k++) { if (gone(k) || gone((k + 1) % NB)) continue; const s = k % 2 ? -1 : 1, b0 = (k + .5) / NB * TAU, b1 = (k + 1.5) / NB * TAU, q = (b, x) => [s * x, Math.cos(b) * RB, .45 + Math.sin(b) * RB];
    tube([q(b0, .68), q(b0, .76), q((b0 + b1) / 2, .83), q(b1, .76), q(b1, .68)], rb * .9, M.BR, { n: 4 }); }
  for (const x of [-.3, .3]) { if (st >= 2 && x > 0) continue; push(); T(x, 0, .45); RY(PI / 2); ring(.41, .026, M.STEEL); pop(); }
  for (const s of [-1, 1]) { if (st >= 2 || (st >= 1 && s < 0)) continue; push(); T(s * .64, 0, .45); RY(s * PI / 2); bell(.3, .41, .53, M.BR, { p: 1.7, rim: .036 }); pop(); }    // shoulder bells
  // head: three big piston valves on a plate, linked by ports, each with its slide looping out the back
  push(); T(0, 0, .84); RY(st >= 2 ? .14 : 0); push(); T(0, 0, .03); box(.96, .34, .06, M.IRON); pop();
  const VH = [.3, .42, .34]; tube([[-.3, 0, .2], [.3, 0, .2]], .05, M.BRD);
  for (let i = -1; i <= 1; i++) { push(); T(i * .3, 0, .06); bigValve(.125, VH[i + 1], p.v ? p.v[i + 1] : 0, st >= 2 && i === 1); pop();
    const zs = .13 + (i + 1) * .05, ln = .2 + (i + 1) * .06; tube([[i * .3 - .05, -.1, zs], [i * .3 - .05, -.12 - ln, zs], [i * .3 + .05, -.12 - ln, zs + .1], [i * .3 + .05, -.1, zs + .1]], .034, M.BR, { n: 4 }); }
  pop();
  mechArm(-1, p.armL || {}); mechArm(1, p.armR || {});
  pop(); pop();
}

// ---------- player stand-in, for scale only ----------
function player(p) {
  const sw = (p && p.sw) || 0;
  for (const s of [-1, 1]) tube([[s * .09, 0, .52], [s * .1, s * sw * .22, .03]], .06, M.PANTS, { cap: 2 });
  tube([[0, 0, .48], [0, 0, .93]], [.15, .18], M.COAT, { cap: 3 });
  push(); T(0, 0, 1.08); ball(.15, M.FACE); T(0, -.03, .05); ellip(.16, .16, .12, M.HAIR); pop();
  push(); T(.04, .18, .72); RY(.45); box(.52, .08, .16, M.IRON); T(0, .045, 0); box(.42, .02, .05, M.JADE); pop();
}

// ---------- poses ----------
const stompCurve = u => u < .72 ? Math.sin(u / .72 * PI / 2) : 1 - Math.pow((u - .72) / .28, 2);
function tubaIdle(t) { const b = Math.sin(t * 1.6); return { hip: b * .012, nod: b * .035, armSw: b * .04, v: [0, 1, 2, 3].map(i => h3(Math.floor(t * 2.5), i, 3) < .25 ? 1 : 0) }; }
function tubaMove(t) { const Tm = 1.7, ph = (t / Tm) % 1, l = ph < .5 ? stompCurve(ph / .5) : 0, r = ph >= .5 ? stompCurve((ph - .5) / .5) : 0;
  const imp = Math.exp(-(ph >= .5 ? ph - .5 : ph + .5) * Tm * 9) + Math.exp(-ph * Tm * 9);
  const fL = ph < .5 ? lerp(-.16, .16, sm(ph / .5)) : lerp(.16, -.16, (ph - .5) / .5), fR = ph >= .5 ? lerp(-.16, .16, sm((ph - .5) / .5)) : lerp(.16, -.16, ph / .5);
  return { liftL: l * .3, liftR: r * .3, fwdL: fL, fwdR: fR, roll: (l - r) * .11, hip: -imp * .07, nod: -imp * .1, armSw: Math.sin(ph * TAU) * .28, v: [0, 1, 2, 3].map(i => imp > .5 ? 1 : 0) }; }
function tubaStomp(v) { const q = seg(v, .72, 1.05), imp = v > 1.05 ? Math.exp(-(v - 1.05) * 6) : 0;
  return { hip: .12 * ss(v, 0, .5) * (1 - seg(v, .95, 1.05)) - .17 * imp, pitch: .2 * ss(v, 0, .55) * (1 - seg(v, .9, 1.05)) - .16 * imp, armUp: 2.1 * ss(v, .1, .6) * (1 - ss(v, .95, 1.08)), jump: .32 * 4 * q * (1 - q), nod: -.2 * imp, v: [1, 1, 1, 1] }; }
function tubaBlast(v, t) { const bow = (ss(v, 0, .3) * .45 + ss(v, .4, .72) * .55) * (1 - ss(v, 2.7, 3.5)), c = seg(v, .8, 2.1), firing = v >= 2.1 && v < 2.5, kick = v > 2.1 ? Math.exp(-(v - 2.1) * 7) : 0;
  return { pitch: -1.1 * bow + .14 * kick + (c > 0 && c < 1 ? jit(t, 3) * .03 : 0), hip: -.08 * bow, armUp: 1.05 * ss(v, .1, .6) * (1 - ss(v, 2.7, 3.4)), hornTilt: .55 - .9 * ss(v, .5, .8) * (1 - ss(v, 2.6, 3.2)),
    hornPulse: c > 0 && c < 1 ? (.04 + .14 * c) * (frame(t) % 2 ? 1 : .35) : firing ? .3 * kick : 0, hornGlow: c > .15 && v < 2.3, v: [0, 1, 2, 3].map(i => c > 0 && c < 1 ? (frame(t) + i) % 2 : 0), nod: .1 * bow }; }
function nyaHover(t) { const f = frame(t); return { z: 1.15 + Math.sin(t * 3) * .06, flap: (f % 2 ? .13 : -.1) + jit(t, 1) * .05, tilt: .55 + jit(t, 2) * .05, claw: h3(Math.floor(t * 1.5), 2, 5) < .3 ? .22 : 0, fr: f, yaw: h3(Math.floor(t * 1.2), 4, 4) < .3 ? jit(t, 9) * .25 : 0 }; }
function nyaMove(t) { const f = frame(t); return { z: 1.1 + Math.sin(t * 5) * .05, flap: (f % 2 ? .2 : -.16), tilt: .15 + jit(t, 2) * .05, sweep: .18, claw: .1, fr: f }; }
function corIdle(t, s) { const k = h3(Math.floor(t * 1.8), s || 0, 6); return { aL: .12, aR: -.12, hop: k < .2 ? .03 : 0, sway: Math.sin(t * 4 + (s || 0)) * .08, v: [0, 1, 2].map(i => h3(Math.floor(t * 3), i + (s || 0), 2) < .3 ? 1 : 0) }; }
function corMove(t, s) { const a = Math.sin(t * 17 + (s || 0)) * .52; return { aL: a, aR: -a, sway: -a * .3, pitch: -.12, v: [0, 0, 0] }; }
function corKick(v) { // v seconds from the start of the rear-up
  const back = ss(v, 0, .22) * (1 - seg(v, .3, .36)), hit = seg(v, .3, .36) * (1 - ss(v, .5, .75));
  return { aL: -.25 * back - .2 * hit, aR: -.75 * back + 1.4 * hit, pitch: .32 * back - .25 * hit, hop: .05 * hit, v: [1, 1, 1] }; }
function basIdle(t) { return { crouch: .05 + Math.sin(t * 4) * .03, lean: Math.sin(t * 2) * .04, roll: Math.sin(t * 1.3) * .03 }; }
function basMove(t) { const Tm = .62, ph = (t / Tm) % 1, hop = Math.abs(Math.sin(ph * TAU)), l = ph < .5 ? Math.sin(ph * TAU) : 0, r = ph >= .5 ? Math.sin((ph - .5) * TAU) : 0;
  return { crouch: .16 * (1 - hop), hop: .07 * hop, liftL: l * .16, liftR: r * .16, fwdL: ph < .5 ? lerp(-.14, .14, ph * 2) : lerp(.14, -.14, ph * 2 - 1), fwdR: ph >= .5 ? lerp(-.14, .14, ph * 2 - 1) : lerp(.14, -.14, ph * 2), lean: -.1 + .06 * hop, roll: (l - r) * .06 }; }
function basShoot(v) { const c = ss(v, 0, .5) * (1 - seg(v, 1.1, 1.16)), snap = v >= 1.1 ? Math.exp(-(v - 1.1) * 5) : 0, q = seg(v, 1.1, 1.45);
  return { crouch: .3 * c, lean: .28 * ss(v, 0, .6) * (1 - seg(v, 1.1, 1.16)) - .3 * snap, lit: v < 1.25 ? Math.floor(seg(v, .15, 1.0) * 4.99) : 0, hop: .24 * 4 * q * (1 - q), mouthPulse: v < 1.1 ? .12 * seg(v, .5, 1.1) * (frame(v) % 2) : .25 * snap }; }
function mechIdle(t) { const k = Math.floor(t / 1.4), u = t - k * 1.4, a0 = (h3(k - 1, 1, 8) - .5) * 1.0, a1 = (h3(k, 1, 8) - .5) * 1.0, over = u < .25 ? Math.sin(seg(u, .08, .25) * PI) * .12 * Math.sign(a1 - a0) : 0;
  const pump = i => { const kk = Math.floor(t / .9 + i * .5); return h3(kk, i, 4) < .4 ? Math.sin(seg((t / .9 + i * .5) % 1, 0, .5) * PI) : 0; };
  return { turret: lerp(a0, a1, seg(u, 0, .1)) + over, armL: { ext: pump(0), raise: .05 }, armR: { ext: pump(1), raise: .05 }, v: [0, 1, 2].map(i => h3(Math.floor(t * 2.2 + i * .3), i, 2) < .4 ? 1 : 0) }; }
function mechMove(t) { const Tm = 1.1, ph = (t / Tm) % 1, l = ph < .5 ? stompCurve(ph * 2) : 0, r = ph >= .5 ? stompCurve(ph * 2 - 1) : 0, imp = Math.exp(-(ph >= .5 ? ph - .5 : ph + .5) * Tm * 10) + Math.exp(-ph * Tm * 10);
  return { liftL: l * .26, liftR: r * .26, fwdL: ph < .5 ? lerp(-.24, .24, sm(ph * 2)) : lerp(.24, -.24, ph * 2 - 1), fwdR: ph >= .5 ? lerp(-.24, .24, sm(ph * 2 - 1)) : lerp(.24, -.24, ph * 2), bob: -.09 * imp + .03, roll: (l - r) * .05,
    turret: Math.sin(ph * TAU) * .12, armL: { raise: .1 + Math.sin(ph * TAU) * .16, ext: imp > .5 ? .6 : 0 }, armR: { raise: .1 - Math.sin(ph * TAU) * .16, ext: imp > .5 ? .6 : 0 }, v: [imp > .4 ? 1 : 0, 0, imp > .4 ? 1 : 0] }; }
function mechStep(ph, half, lift) { ph = ((ph % 1) + 1) % 1; const l = ph < .5 ? stompCurve(ph * 2) : 0, r = ph >= .5 ? stompCurve(ph * 2 - 1) : 0;
  return { liftL: l * lift, liftR: r * lift, fwdL: ph < .5 ? lerp(-half, half, sm(ph * 2)) : lerp(half, -half, ph * 2 - 1), fwdR: ph >= .5 ? lerp(-half, half, sm(ph * 2 - 1)) : lerp(half, -half, ph * 2), l, r }; }
const stepped = (x, n) => Math.min(1, Math.ceil(x * n - 1e-6) / n);

const MODELS = { e1: tuba, e2: nyatiti, e3: cornet, e4: bassoon, mb1: mech };
function pose(key, state, t) {
  if (key === 'e1') return state === 'move' ? tubaMove(t) : tubaIdle(t);
  if (key === 'e2') return state === 'move' ? nyaMove(t) : nyaHover(t);
  if (key === 'e3') return state === 'move' ? corMove(t) : corIdle(t);
  if (key === 'e4') return state === 'move' ? basMove(t) : basIdle(t);
  return state === 'move' ? mechMove(t) : mechIdle(t);
}
function drawEnemy(key, p, stage) { p.stage = stage || 0; if (key === 'e2') { push(); T(0, 0, p.z == null ? 1.15 : p.z); RZ(p.yaw || 0); nyatiti(p); pop(); } else MODELS[key](p); }
function study(Sg, key, state, stage, t, yaw) { Sg.begin(); place(0, 0, yaw, () => drawEnemy(key, pose(key, state, t), stage)); }

// ---------- attack vignettes (stage coordinates: X screen-right, Y up-screen, metres) ----------
const norm = (x, y) => { const l = Math.hypot(x, y) || 1; return [x / l, y / l]; };
function drawPlayer(x, y, fx, fy, sw) { place(x, y, yawTo(fx, fy), () => player({ sw: sw || 0 })); }
function dodge(u, a, b, back0, back1) { return ss(u, a, b) * (1 - ss(u, back0, back1)); }

const ACT = {
 e1: {
  stomp: { name: 'Stomp', dur: 4.3, draw(Sg, u, t) { const A = [-2.3, 1.0], P = [1.9, -.9], d = norm(P[0] - A[0], P[1] - A[1]), adv = Math.min(u, 1.7) * .376, x = A[0] + d[0] * adv, y = A[1] + d[1] * adv;
    const p = u < 1.7 ? tubaMove(u) : tubaStomp(u - 1.7);
    if (u < 1.7) for (const ft of [.85, 1.7]) { const q = seg(u, ft, ft + .3); if (q > 0 && q < 1) Sg.tele.push({ k: 'ring', x: A[0] + d[0] * ft * .376, y: A[1] + d[1] * ft * .376, r: .4 + q * .5, w: .09, a: .7 * (1 - q) }); }
    if (u >= 1.72 && u < 2.75) Sg.tele.push({ k: 'disc', x, y, r: 2.0, f: seg(u, 1.72, 2.72) });
    if (u >= 2.75 && u < 3.3) { const q = seg(u, 2.75, 3.25); Sg.tele.push({ k: 'ring', x, y, r: .5 + q * 1.7, w: .16, a: 1 - q * .8 }); }
    place(x, y, yawTo(d[0], d[1]), () => drawEnemy('e1', p, 0));
    const back = dodge(u, 2.1, 2.5, 3.6, 4.2) * .9; drawPlayer(P[0] + d[0] * back, P[1] + d[1] * back, -d[0], -d[1], Math.sin(u * 14) * (back > .02 && back < .88 ? 1 : 0)); } },
  blast: { name: 'Air blast', dur: 4.8, draw(Sg, u, t) { const A = [-3.9, 1.9], P = [.8, -.6], d = norm(P[0] - A[0], P[1] - A[1]), rec = .35 * ss(u, 2.1, 2.3) * (1 - ss(u, 3.4, 4.5)), x = A[0] - d[0] * rec, y = A[1] - d[1] * rec;
    const p = tubaBlast(u, t), RNG = 8.5, HA = .2;       // 8.5 m long, 0.2 rad half-angle: the same 1.7 m half-width at the far end as before
    if (u > .5 && u < 2.25) Sg.tele.push({ k: 'wedge', x: x + d[0] * .9, y: y + d[1] * .9, dx: d[0], dy: d[1], r: RNG, cos: Math.cos(HA), f: seg(u, .7, 2.1) });
    place(x, y, yawTo(d[0], d[1]), () => drawEnemy('e1', p, 0));
    if (u >= 2.1) for (let k = 0; k < 7; k++) { const dk = (u - 2.1) * 11 - k * .85; if (dk <= .2 || dk > RNG) continue; const wdt = dk * Math.tan(HA), a = .75 * (1 - dk / (RNG + .4)), n = 3 + (k % 2);
      for (let j = 0; j < n; j++) { const o = (j / (n - 1) - .5) * 2 * wdt; puff(x + d[0] * (.9 + dk) - d[1] * o, y + d[1] * (.9 + dk) + d[0] * o, 1.35 - dk * .08, .2 + dk * .04, a, j % 2 ? M.PUFFD : M.PUFF); } }
    const sd = dodge(u, 1.5, 1.9, 3.6, 4.4) * 2.0; drawPlayer(P[0] - d[1] * sd, P[1] + d[0] * sd, -d[0], -d[1], Math.sin(u * 14) * (sd > .05 && sd < 1.95 ? 1 : 0)); } } },
 e2: {
  swoop: { name: 'Swoop', dur: 6.6, draw(Sg, u, t) { const half = u >= 3.3, v = half ? u - 3.3 : u, A = half ? [2.7, .5] : [-2.7, .9], B = half ? [-2.7, .9] : [2.7, .5], P = [0, -.5], C = [2 * P[0] - (A[0] + B[0]) / 2, 2 * P[1] - (A[1] + B[1]) / 2];
    const bez = s => [(1 - s) * (1 - s) * A[0] + 2 * s * (1 - s) * C[0] + s * s * B[0], (1 - s) * (1 - s) * A[1] + 2 * s * (1 - s) * C[1] + s * s * B[1]], tan = s => norm(2 * (1 - s) * (C[0] - A[0]) + 2 * s * (B[0] - C[0]), 2 * (1 - s) * (C[1] - A[1]) + 2 * s * (B[1] - C[1]));
    const s = sm(seg(v, .9, 1.55)), pos = bez(s), f = frame(t), arcS = Math.sin(PI * s); let dir = tan(s), p;
    if (v < .9) { const c = ss(v, 0, .35); p = { z: 1.2 + c * .15, tilt: lerp(.55, 1.0, c), flap: lerp(0, -.42, c) + (f % 2 ? .07 : -.07), claw: .55 * c, fr: f }; pos[0] += jit(t, 5) * .06 * c; pos[1] += jit(t, 6) * .06 * c;
      const pts = []; for (let k = 1; k <= 12; k++) pts.push(bez(k / 12.5)); Sg.tele.push({ k: 'dots', pts, r: .13, f: seg(v, .1, .85) }); }
    else if (v < 1.55) p = { z: 1.35 - .8 * arcS, tilt: lerp(1.0, -.75, ss(v, .9, 1.05)) + .5 * seg(v, 1.4, 1.55), flap: .28, sweep: .75 * arcS, claw: s > .25 && s < .75 ? 1 : .55, fr: f };
    else { const b = seg(v, 1.55, 2.3); p = { z: 1.2 + Math.sin(t * 3) * .05, tilt: lerp(1.15, .55, sm(b)), flap: b < 1 ? Math.sin(v * 16) * .4 * (1 - b) : (f % 2 ? .13 : -.1), claw: 0, fr: f };
      const turn = stepped(seg(v, 2.35, 2.95), 3), back = norm(P[0] - B[0], P[1] - B[1]); const a0 = yawTo(dir[0], dir[1]); let a1 = yawTo(back[0], back[1]); while (a1 - a0 > PI) a1 -= TAU; while (a1 - a0 < -PI) a1 += TAU; p.yawAbs = lerp(a0, a1, turn); }
    const yaw = p.yawAbs != null ? p.yawAbs : yawTo(dir[0], dir[1]);
    place(pos[0], pos[1], yaw, () => { push(); T(0, 0, p.z); nyatiti(p); pop(); });
    const dg = dodge(v, .95, 1.2, 2.3, 2.9) * 1.1; drawPlayer(P[0], P[1] + dg, pos[0] - P[0], pos[1] - P[1] - dg, Math.sin(u * 14) * (dg > .05 && dg < 1.05 ? 1 : 0)); } } },
 e3: {
  swarm: { name: 'Swarm jab', dur: 2.6, draw(Sg, u, t) { const P = [0, -.1], angs = [3.6, 4.5, 5.5, .5, 2.2];
    for (let i = 0; i < 5; i++) { const c = (u + i * .52) % 2.6, a = angs[i] + Math.sin(t * .8 + i) * .1; let r, p;
      if (c < .9) { r = lerp(2.5, 1.05, c / .9); p = corMove(t, i); } else if (c < 1.65) { p = corKick(c - .9); r = 1.05 - .3 * seg(c, 1.2, 1.26) * (1 - ss(c, 1.4, 1.65)); } else { r = lerp(1.05, 2.5, sm(seg(c, 1.65, 2.6))); p = corMove(t * .8, i); p.pitch = .1; }
      const x = P[0] + Math.cos(a) * r, y = P[1] + Math.sin(a) * r; place(x, y, yawTo(-Math.cos(a), -Math.sin(a)), () => cornet(p));
      if (c > 1.22 && c < 1.42) { const q = seg(c, 1.22, 1.42); puff(P[0] + Math.cos(a) * (.55 - q * .15), P[1] + Math.sin(a) * (.55 - q * .15), .45, .1 + q * .1, .8 * (1 - q)); } }
    drawPlayer(P[0], P[1], Math.cos(t * .9), Math.sin(t * .9) - .4, 0); } } },
 e4: {
  shoot: { name: 'Shoot', dur: 3.8, draw(Sg, u, t) { const A = [-2.4, .9], P = [2.0, -.8], d = norm(P[0] - A[0], P[1] - A[1]), rec = .45 * seg(u, 1.1, 1.45) * (1 - seg(u, 2.2, 3.4)), x = A[0] - d[0] * rec, y = A[1] - d[1] * rec;
    let p = u < 1.7 ? basShoot(u) : u < 2.2 ? basIdle(t) : u < 3.4 ? basMove(u - 2.2) : basIdle(t);
    if (u > .1 && u < 1.12) Sg.tele.push({ k: 'line', x0: x + d[0] * .5, y0: y + d[1] * .5, x1: x + d[0] * 6.2, y1: y + d[1] * 6.2, w: .34, f: seg(u, .15, 1.1) });
    place(x, y, yawTo(d[0], d[1]), () => drawEnemy('e4', p, 0));
    if (u >= 1.1 && u < 1.72) { const dk = .5 + (u - 1.1) * 10.5, hz = dd => lerp(1.72, 1.0, seg(dd, .5, 5));
      for (let k = 1; k < 4; k++) { const dd = dk - k * .34; if (dd < .5) continue; puff(A[0] + d[0] * dd, A[1] + d[1] * dd, hz(dd), .14 - k * .025, .7 - k * .18, k % 2 ? M.PUFFD : M.PUFF); }
      place(A[0] + d[0] * dk, A[1] + d[1] * dk, yawTo(d[0], d[1]), () => { push(); T(0, 0, hz(dk)); ball(.13, M.SHOT); RX(-PI / 2); ring(.2, .05, M.SHOTR); pop(); }); }
    const sd = dodge(u, 1.15, 1.4, 2.4, 3.1) * 1.2; drawPlayer(P[0] - d[1] * sd, P[1] + d[0] * sd, -d[0], -d[1], Math.sin(u * 14) * (sd > .05 && sd < 1.15 ? 1 : 0)); } } },
 mb1: {
  punch: { name: 'Chain punch', dur: 4.8, draw(Sg, u, t) { const A = [-2.6, .5], P = [2.3, -1.3], dx = P[0] - A[0], dy = P[1] - A[1], Dd = Math.hypot(dx, dy), legs = yawTo(.35, -1), so = SHX * MK, aim = yawTo(dx, dy) + Math.asin(so / Dd);
    const hs = 2.22 * MK, Dg = Math.sqrt(Dd * Dd - so * so), raiseA = PI / 2 - Math.atan((hs - .2) / Dg), total = Math.hypot(Dg, hs - .2), range = (total - 2.1 * MK) / MK;
    let rel = aim - legs; while (rel > PI) rel -= TAU; while (rel < -PI) rel += TAU; const rest = -.45;
    const tur = lerp(rest, rel, stepped(seg(u, .05, .42), 2)) + (u > .42 && u < .6 ? Math.sin(seg(u, .42, .6) * PI) * .07 : 0) + (rest - rel) * stepped(seg(u, 3.6, 4.0), 2);
    const raise = raiseA * stepped(seg(u, .45, .95), 3) * (1 - ss(u, 2.95, 3.5)), shot = range * (seg(u, 1.3, 1.42) * (1 - ss(u, 1.75, 2.9)));
    const ext = u < 1.3 ? -.5 * ss(u, .95, 1.25) : 1 - ss(u, 2.9, 3.3), hit = u >= 1.42 ? Math.exp(-(u - 1.42) * 6) : 0;
    const p = { turret: tur, pitch: -.05 * hit, armR: { raise, ext, shot }, armL: { raise: .05 + .25 * ss(u, .5, 1.2) * (1 - ss(u, 1.3, 1.5)) * -1, ext: 0 }, v: u < .45 ? [0, 0, 0] : u < 1.3 ? [1, 1, 1] : u < 2.9 ? [0, 1, 2].map(i => u > 1.42 + i * .12 ? 0 : 1) : [0, 1, 2].map(i => (frame(t) + i) % 3 === 0 ? 1 : 0), bob: -.04 * hit };
    if (u > .5 && u < 1.44) { Sg.tele.push({ k: 'line', x0: A[0] + dx * .2, y0: A[1] + dy * .2, x1: P[0], y1: P[1], w: .22, f: seg(u, .5, 1.3) }); Sg.tele.push({ k: 'disc', x: P[0], y: P[1], r: 1.0, f: seg(u, .5, 1.3) }); }
    if (u >= 1.42 && u < 1.9) { const q = seg(u, 1.42, 1.85); Sg.tele.push({ k: 'ring', x: P[0], y: P[1], r: .3 + q * .9, w: .13, a: 1 - q * .8 }); }
    place(A[0], A[1], legs, () => drawEnemy('mb1', p, 0));
    const sd = dodge(u, 1.0, 1.28, 3.0, 3.8) * 1.7; drawPlayer(P[0] - dy / Dd * sd, P[1] + dx / Dd * sd, -dx, -dy, Math.sin(u * 14) * (sd > .05 && sd < 1.65 ? 1 : 0)); } },
  spin: { name: 'Spin (phase 2)', dur: 5.2, draw(Sg, u, t) { const A0 = [-1.1, 1.0], P0 = [1.5, -.8], P1 = [3.7, -2.9], d = norm(P0[0] - A0[0], P0[1] - A0[1]), legs = yawTo(d[0], d[1]), q = seg(u, 1.2, 3.6), spinning = u > 1.2 && u < 3.6;
    // it walks at the player while it spins: three slow strides at about 0.55 m a second, roughly half its normal walk
    const HALF = .2, wq = seg(u, 1.2, 3.7), amp = ss(u, 1.2, 1.45) * (1 - ss(u, 3.5, 3.7)), adv = wq * 1.5 * 4 * HALF * MK, A = [A0[0] + d[0] * adv, A0[1] + d[1] * adv], stp = mechStep(wq * 1.5, HALF * amp, .22 * amp);
    const imp = amp * (Math.exp(-((wq * 1.5) % .5) * 14));
    const th = 30 * (q - .5 * q * q) + (spinning ? Math.sin(u * 11) * .35 * (1 - q) : 0) + (u >= 3.6 ? Math.sin((u - 3.6) * 9) * .3 * Math.exp(-(u - 3.6) * 2.5) : 0);
    const out = .7 * ss(u, .1, .7) * (1 - ss(u, 3.9, 4.7)), reach = ss(u, .5, 1.15) * (1 - ss(u, 3.7, 4.4)), a = { out, ext: reach, shot: .65 * reach, raise: 0 };
    const p = { turret: th, roll: (spinning ? Math.sin(u * 13) * .05 : 0) + (stp.l - stp.r) * .04, liftL: stp.liftL, liftR: stp.liftR, fwdL: stp.fwdL, fwdR: stp.fwdR, armL: a, armR: a,
      v: spinning ? [0, 1, 2].map(i => (frame(t) + i) % 2) : u < 1.2 ? [1, 1, 1] : [0, 1, 2].map(i => (frame(t * .5) + i) % 3 ? 0 : 1), bob: (spinning ? -.05 : 0) - .05 * imp };
    if (u > .1 && u < 3.7) Sg.tele.push({ k: 'disc', x: A[0], y: A[1], r: 3.05 * MK, f: seg(u, .1, 1.2) });
    place(A[0], A[1], legs, () => drawEnemy('mb1', p, 0));
    if (spinning) for (const s of [-1, 1]) { const ang = legs + th, R = (SHX + 2.75 * Math.sin(.7)) * MK, fx = A[0] + Math.cos(ang) * s * R, fy = A[1] + Math.sin(ang) * s * R; for (let k = 0; k < 3; k++) puff(fx + jit(t, k + s) * .5, fy + jit(t, k + 9 + s) * .5, .12 + k * .12, .1, .7, k % 2 ? M.SPARK : M.PUFFD); }
    const g = dodge(u, .25, .95, 4.3, 5.1); drawPlayer(lerp(P0[0], P1[0], g), lerp(P0[1], P1[1], g), A[0] - P0[0], A[1] - P0[1], Math.sin(u * 14) * (g > .03 && g < .97 ? 1 : 0)); } } }
};
function action(Sg, key, name, t) { const a = ACT[key][name], u = t % a.dur; Sg.begin(); a.draw(Sg, u, t); }
function lineup(Sg, t) { Sg.begin(); const f = PI + .4;
  [[-5.7, -.25, 0], [-5.05, .35, 1], [-4.55, -.55, 2]].forEach(c => place(c[0], c[1], f + c[2] * .5 - .4, () => cornet(corIdle(t, c[2]))));
  place(-3.35, 0, f - .2, () => drawEnemy('e4', basIdle(t), 0));
  place(-2.05, -.2, f + .5, () => player({}));
  place(-.35, .1, f - .1, () => drawEnemy('e2', nyaHover(t), 0));
  place(1.8, 0, f + .15, () => drawEnemy('e1', tubaIdle(t), 0));
  place(4.7, .1, f - .15, () => drawEnemy('mb1', mechIdle(t), 0)); }

root.EN = { study, action, lineup, ACT, MODELS, pose, drawEnemy, place };
})(typeof window !== 'undefined' ? window : globalThis);
