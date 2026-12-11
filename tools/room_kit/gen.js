// Room kit + stretch generator for the climb. A stretch is one continuous walk up a hillside of terraces:
// combat rooms (terraces, plazas, ledges, stair fights, bridges) joined by stair connectors, each room higher
// and further back than the last. Output is plain geometry (boxes, sprites, lights) for the look-study renderer.
// Room space: x, y on the floor (metres), z up. The fixed camera looks from +x +y: back edges are x0 / y0
// (top of the screen), front edges are x1 / y1 (bottom of the screen).
(function (root) {
'use strict';
const E3 = root.ENV3;
function rngOf(seed) { let a = seed >>> 0; return () => { a = (a + 0x6D2B79F5) | 0; let t = Math.imul(a ^ (a >>> 15), 1 | a); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }
const rf = (r, a, b) => a + r() * (b - a), ri = (r, a, b) => Math.floor(a + r() * (b - a + 1)), pick = (r, a) => a[Math.floor(r() * a.length)];
function wpick(r, items, wf) { let tot = 0; for (const it of items) tot += wf(it); let x = r() * tot; for (const it of items) { x -= wf(it); if (x <= 0) return it; } return items[items.length - 1]; }
const hexF = E3.hexF, SODIUM = hexF('#ffb45c'), WARM = hexF('#ffc98a'), JADE = hexF('#74d1bd'), PALE = hexF('#e8e4ff');

// ---------- areas (sub-environment bands) ----------
const AREAS = {
  low: { name: 'Low city', blurb: 'Street music and jazz: plaster tenements, arcades, stairs worn by buskers.', floor: 'paving', alt: 'paving', trim: 'stoneTop', parapet: 'plaster', retain: 'retain', facades: ['facade', 'facadeDark', 'facadeBrick'], roofs: ['roofTar', 'roofTar', 'roofGarden'], tree: 'fig', bush: 'moss', lamp: 'lamp', time: 'dusk', weather: 'clear', lit: .12 },
  terraces: { name: 'Market terraces', blurb: 'Everyday life stacked up the slope: stalls, crates, laundry lines, warm plaster.', floor: 'paving', alt: 'boards', trim: 'stoneTop', parapet: 'plasterWarm', retain: 'retain', facades: ['facadeWarm', 'facadeWarm', 'facade'], roofs: ['roofGarden', 'roofTar'], tree: 'fig', bush: 'fern', lamp: 'lamp', time: 'morning', weather: 'mist', lit: .06 },
  gardens: { name: 'Civic gardens', blurb: 'Nicer plazas: gravel walks, hedges, fountains, bandshells, a glasshouse.', floor: 'gravel', alt: 'paving', trim: 'stoneTop', parapet: 'plaster', retain: 'retain', facades: ['facade', 'facadeWarm'], roofs: ['roofGarden', 'roofGarden', 'roofTar'], tree: 'leaf', bush: 'leaf', lamp: 'lamp', time: 'overcast', weather: 'clear', lit: .05 },
  concert: { name: 'Concert district', blurb: 'Grand and quiet: marble, colonnades, opera stairs, first snow.', floor: 'marbleTile', alt: 'stoneTop', trim: 'stoneTop', parapet: 'marble', retain: 'marble', facades: ['facadeMarble', 'facadeMarble', 'facade'], roofs: ['roofTar', 'roofGarden'], tree: 'leaf', bush: 'moss', lamp: 'lamp', time: 'overcast', weather: 'snow', lit: .2 },
};

// ---------- room types ----------
// cls: O open (release), M middle, T tight (tension), S special non-combat. L = length along travel, W = width across.
const TYPES = {
  plaza:     { name: 'Plaza', cls: 'O', t: .15, L: [16, 19], W: [16, 19], w: 3, about: 'Open square, a feature in the middle, everything else pushed to the edges.', play: 'Room to kite. The feature in the middle is the only thing to circle, and big enemies get space to telegraph.' },
  terrace:   { name: 'Long terrace', cls: 'O', t: .3, L: [10, 12], W: [19, 23], w: 2, about: 'A wide, shallow shelf on the hillside with planting behind and a view in front.', play: 'A wide, shallow fight. Enemies come along the shelf, so you keep choosing which flank to clear.' },
  court:     { name: 'Courtyard', cls: 'M', t: .45, L: [13, 15], W: [13, 15], w: 2, about: 'Enclosed on its back sides by walls; a well or fountain off-centre.', play: 'Walls on two sides make the corners matter; the well is the one piece of cover.' },
  street:    { name: 'Street', cls: 'M', t: .5, L: [19, 23], W: [10, 11], w: 2, areas: ['low', 'terraces', 'concert'], about: 'A climbing street: road down the middle, life on the pavements.', play: 'The road is the open fight; the pavements hold the clutter and the perches.' },
  market:    { name: 'Market lanes', cls: 'M', t: .5, L: [15, 18], W: [15, 18], w: 2, areas: ['terraces', 'low'], about: 'Stalls along the back edges, one lane through the middle; awnings only over the stalls.', play: 'Stalls make a U. Enemies shelter behind counters, and notes fly over the low ones.' },
  water:     { name: 'Water court', cls: 'M', t: .4, L: [15, 17], W: [15, 17], w: 1.5, areas: ['gardens', 'low', 'terraces'], about: 'Channels block feet, not notes; little bridges cross them.', play: 'Channels stop your feet but not your notes. Bridges are the chokepoints, and a dash across is a skill.' },
  rooftops:  { name: 'Rooftops', cls: 'M', t: .55, L: [15, 17], W: [14, 16], w: 1.5, areas: ['low', 'terraces'], about: 'Three or four roofs at different heights joined by planks and short steps.', play: 'Small steps between roofs. Planks are the short routes and the gaps are the danger.' },
  ledge:     { name: 'Ledge climb', cls: 'T', t: .85, L: [19, 22], W: [6, 7], w: 2.5, rise: 3, straight: true, about: 'A narrow shelf climbing along a wall, the drop on the camera side.', play: 'Tension: a narrow shelf that climbs. The fight comes at you along one line, with the drop beside you.' },
  stairhall: { name: 'Stair fight', cls: 'T', t: .7, L: [14, 16], W: [11, 13], w: 1, rise: 4.5, straight: true, stair: true, about: 'The room is a grand flight: fight up two landings.', play: 'Fight upward. The bassoon holds the top landing while swarms pour down the flights.' },
  bridge:    { name: 'Bridge', cls: 'T', t: .6, L: [18, 22], W: [6, 7], w: 1.5, straight: true, about: 'A deck across a gap between terraces, open on both sides.', play: 'Open on both sides, narrow underfoot. Flyers love it.' },
  overlook:  { name: 'Overlook', cls: 'O', t: .05, L: [9, 11], W: [16, 19], w: 1, special: true, combat: false, about: 'A breath: no fight, a bench, the crown in view.', play: 'No fight. A bench, the crown in view, and the music opens up.' },
  buskers:   { name: "Busker's Steps", cls: 'O', t: .25, L: [16, 18], W: [16, 18], w: 1, special: true, areas: ['low', 'terraces'], about: 'A plaza with a busking stage and an abandoned piano.', play: 'The stage is a perch at the back, and the piano answers your notes.' },
  bandshell: { name: 'Bandshell', cls: 'O', t: .2, L: [17, 19], W: [17, 19], w: 1, special: true, areas: ['gardens', 'concert'], about: 'A shell stage in the back corner, park chairs along the sides.', play: 'Notes played into the shell could ring back. Chairs line the sides and the lawn stays open.' },
  melody:    { name: 'Melody door', cls: 'S', t: .1, L: [9, 10], W: [11, 12], w: 1, special: true, combat: false, about: 'A small court with an etched stone door; echo it to open a side alcove.', play: 'Echo the etched melody to open an alcove with a reward. Optional.' },
  safe:      { name: 'Safe zone', cls: 'S', t: 0, L: [10, 11], W: [12, 13], w: 1, special: true, combat: false, about: 'Warm interior seen as a cutaway: studio, record shop, luthier or glasshouse. Workbench inside.', play: 'Warm light, never an enemy, the workbench, and a resident who speaks in notes.' },
  reward:    { name: 'Reward landing', cls: 'S', t: .1, L: [7, 8], W: [8, 9], w: 1, special: true, combat: false, about: 'A small landing with the room reward on a plinth.', play: "The room's reward on a plinth: a short breath before the next climb." },
  miniboss:  { name: 'Miniboss plaza', cls: 'O', t: .2, L: [20, 22], W: [20, 22], w: 0, special: true, end: true, about: 'The band’s big fight: a wide plaza ringed by low planters.', play: "The band's big fight. A ring of planters gives the miniboss a circle to stomp around." },
  amphi:     { name: 'The amphitheater', cls: 'O', t: .2, L: [22, 24], W: [24, 26], w: 0, special: true, end: true, areas: ['concert'], about: 'The crown: tiers rise behind the stage, the whole city below.', play: 'The finale: tiers rise behind the stage, and the last human waits above.' },
};
Object.assign(TYPES, {
  alley: { name: 'Alley', cls: 'T', t: .8, L: [13, 16], W: [5.5, 6.5], w: 2 },
  grand: { name: 'Grand square', cls: 'O', t: .1, L: [25, 29], W: [23, 27], w: .7, areas: ['low', 'gardens', 'concert'] },
});
const PLACE = {
  plaza: ['A neighbourhood square: benches under trees, a fountain or a statue in the middle, the caf\u00e9s long shut.', 'Space to move and to read big attacks; the centrepiece is the one thing to circle.'],
  grand: ['A civic square two screens across: a stopped tram along one side, caf\u00e9 tables, a clock tower base.', 'The biggest breath in a stretch: room to run, and the most enemies at once.'],
  terrace: ['A long shelf on the hillside: planters and benches against the wall behind, a parapet and the view in front.', 'The fight comes along the shelf, so you keep turning to one flank or the other.'],
  court: ['A courtyard between buildings: shopfronts on two sides, a well, washing on the line.', 'Corners matter; the well is the one thing to put between you and a charge.'],
  street: ['A climbing street: a road down the middle, kiosks and benches on the pavements.', 'The road is open ground; the pavements hold the clutter.'],
  market: ['Stall rows under coloured awnings along the back, crates everywhere, one lane through the middle.', 'Enemies shelter behind counters; notes fly over the low ones.'],
  water: ['An old water garden: two channels with footbridges, reeds growing out of the stone.', 'Channels stop your feet but not your notes; fights bunch up at the footbridges.'],
  rooftops: ['The flat roofs of a block, at different heights, joined by planks: water tanks, AC units, washing.', 'Short drops and planks between roofs; the gaps are where you lose ground.'],
  alley: ['A narrow lane between buildings: shopfronts close on one side, a parapet on the other.', 'Close quarters: everything comes at you down one line.'],
  ledge: ['A narrow walkway climbing along a wall in three short flights, the drop beside you.', 'The tightest climb: you fight on the steps with nowhere wide to go.'],
  stairhall: ['A grand public stair with two landings and planters at the sides.', 'Fight upward: the shooter holds the top while the small ones pour down.'],
  bridge: ['A footbridge over the gap between two terraces, lamps on the railings.', 'Open on both sides and narrow underfoot; flyers love it.'],
  overlook: ['A small terrace at the edge with a bench and a coin telescope pointed at the crown.', 'No fight: a breath, and a look at where you are going.'],
  buskers: ['The busking corner: a low stage, an abandoned upright piano, open cases still holding coins.', 'The stage is a perch at the back; the piano answers your notes.'],
  bandshell: ['A shell stage in the park with rows of chairs still facing it.', 'The lawn is open; the chairs line the sides.'],
  melody: ['A quiet court with a stone door etched with a melody.', 'Echo the melody to open an alcove with a reward. Optional.'],
  safe: ['A warm room seen as a cutaway: recording studio, record shop, luthier or glasshouse, with the workbench inside.', 'Never a fight. Rest, retune, and a resident who speaks in notes.'],
  reward: ['A small landing with the reward on a plinth, a bench and two trees.', 'A short breath before the next climb.'],
  miniboss: ['The area\u2019s main square: a stopped tram, a clock tower base, caf\u00e9 tables, planters in a ring.', 'The big fight of the area, with room to circle.'],
  amphi: ['The open-air amphitheater at the crown: tiers rise behind the stage, the whole city below.', 'The finale, and the last human.'],
};
for (const k in PLACE) { TYPES[k].about = PLACE[k][0]; TYPES[k].play = PLACE[k][1]; }
Object.assign(TYPES, {
  arcade: { name: 'Covered arcade', cls: 'T', t: .75, L: [16, 20], W: [6, 7], w: 1, indoor: true, close: true },
  stairwell: { name: 'Stairwell', cls: 'T', t: .8, L: [11, 13], W: [7, 8], w: 1, indoor: true, close: true, rise: 3.4, straight: true },
  backrooms: { name: 'Back rooms', cls: 'T', t: .7, L: [11, 13], W: [10, 12], w: 1, indoor: true, close: true },
  club: { name: 'Jazz club', cls: 'M', t: .55, L: [13, 15], W: [12, 14], w: 1, indoor: true, areas: ['low', 'terraces'] },
  shop: { name: 'Music shop', cls: 'T', t: .7, L: [11, 13], W: [9, 10], w: 1, indoor: true, areas: ['terraces', 'low'] },
  hall: { name: 'Rehearsal hall', cls: 'O', t: .3, L: [16, 18], W: [15, 17], w: 1, indoor: true, areas: ['gardens', 'concert'] },
  concourse: { name: 'Station concourse', cls: 'O', t: .25, L: [20, 23], W: [15, 17], w: 1, indoor: true, areas: ['low', 'concert', 'terraces'] },
  glasshouse: { name: 'Glasshouse', cls: 'M', t: .45, L: [15, 17], W: [13, 15], w: 1, indoor: true, areas: ['gardens'] },
});
Object.assign(PLACE, {
  club: ['A bar with a small stage: round tables, the counter along the back wall, lamps still warm.', 'Close and dim. Tables break up the floor, and the stage is a step up in the corner.'],
  shop: ['A corner shop: shelves of tins and jars, a counter, crates in the aisle.', 'A short, close fight in the aisles between the counters.'],
  hall: ['An assembly hall: tall windows, a wooden floor, rows of chairs pushed to the walls.', 'Open and bright inside; the chairs line the edges.'],
  arcade: ['A covered shopping arcade: shop windows down one side, tiled floor, benches in the middle.', 'A long, narrow fight with the shop windows at your back.'],
  stairwell: ['A tenement stairwell: tiled walls, a handrail, one flight and a landing.', 'Close quarters on the steps; the fight comes down at you.'],
  backrooms: ['Storerooms behind the shops: partition walls, shelves, crates stacked high.', 'Short sightlines; enemies come round the partitions.'],
  concourse: ['A station concourse: a long hall with tall windows, the departure board still up, benches in rows.', 'A big indoor breath; pillars stand only along the walls.'],
  glasshouse: ['An overgrown glasshouse: planting beds, a gravel path, a piano among the palms.', 'The beds stop your feet; the glass roof hides nothing.'],
});
for (const k of ['club', 'shop', 'hall', 'concourse', 'glasshouse', 'arcade', 'stairwell', 'backrooms']) { TYPES[k].about = PLACE[k][0]; TYPES[k].play = PLACE[k][1]; }
TYPES.club.name = 'Bar and stage'; TYPES.shop.name = 'Corner shop'; TYPES.hall.name = 'Assembly hall';
TYPES.landing = { name: 'Landing', cls: 'C', t: .3, L: [6, 7], W: [6.5, 7.5], w: 0, hidden: true, combat: false, about: 'A small flat landing between flights.', play: 'A flat rest between flights.' };
const CONNS = { stairs: 'Stair flight', landing: 'Stairs with a landing', ramp: 'Ramp', level: 'Level walk' };

// ---------- geometry helpers ----------
const STEP_RISE = .3, STEP_RUN = .5, BOT = -60;
function Ctx(area, r, det) { this.A = AREAS[area]; this.area = area; this.r = r; this.det = det; this.boxes = []; this.sprites = []; this.lights = []; this.wires = []; this.spawns = []; }
Ctx.prototype.box = function (o) { this.boxes.push(o); return o; };
Ctx.prototype.spr = function (o) { this.sprites.push(o); return o; };
Ctx.prototype.light = function (x, y, z, c, i, r) { this.lights.push({ x, y, z, c, i, r }); };
function edgeLen(R, e) { return e[0] === 'x' ? R.y1 - R.y0 : R.x1 - R.x0; }
function edgeAt(R, e, a, inset) { // point on edge e at coordinate a, moved inset metres into the room
  if (e === 'x0') return [R.x0 + inset, a]; if (e === 'x1') return [R.x1 - inset, a]; if (e === 'y0') return [a, R.y0 + inset]; return [a, R.y1 - inset]; }
function edgeRange(R, e) { return e[0] === 'x' ? [R.y0, R.y1] : [R.x0, R.x1]; }
function openOn(R, e) { return R.open.filter(o => o.edge === e); }
function freeSegs(R, e, pad) { // parts of an edge not taken by openings
  const [a, b] = edgeRange(R, e), cuts = openOn(R, e).map(o => [o.a0 - (pad || 0), o.a1 + (pad || 0)]).sort((p, q) => p[0] - q[0]); const out = []; let c = a;
  for (const [p, q] of cuts) { if (p > c) out.push([c, Math.min(p, b)]); c = Math.max(c, q); } if (c < b) out.push([c, b]); return out.filter(s => s[1] - s[0] > .3); }
function nearOpen(R, x, y, d) { for (const o of R.open) { const m = (o.a0 + o.a1) / 2, [px, py] = edgeAt(R, o.edge, m, 0); if (Math.hypot(x - px, y - py) < d + (o.a1 - o.a0) / 2) return true; } return false; }
function solid(C, R, o) { C.box(o); R.obs.push([o.x0, o.y0, o.x1, o.y1]); return o; }
function free(R, x, y, rad) { if (x < R.x0 + rad || x > R.x1 - rad || y < R.y0 + rad || y > R.y1 - rad) return false; for (const b of R.obs) if (x > b[0] - rad && x < b[2] + rad && y > b[1] - rad && y < b[3] + rad) return false; return true; }
const zAt = (R, x, y) => R.floor ? R.floor(x, y) : R.z;

// standard terrain, parapets on front edges, dressing along back edges
function terrain(C, R, top) { const holes = R.notch ? [R.notch] : []; for (const p of subtract({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1 }, holes)) C.box({ x0: p.x0, y0: p.y0, x1: p.x1, y1: p.y1, z0: BOT, z1: R.z, top: top || C.A.floor, sx: R.wallFace || C.A.retain, sy: R.wallFace || C.A.retain, grime: false, seed: R.i * 13 + 1, wins: .3 }); if (R.notch) notchFill(C, R); }
// L-shaped rooms: a corner without openings is taken by a raised garden (side corners) or a building (the back corner)
function pickNotch(C, R) { if (R.floor || C.r() > .42) return; const r = C.r, w = (R.x1 - R.x0) * rf(r, .28, .4), d = (R.y1 - R.y0) * rf(r, .28, .4); if (w < 4 || d < 4) return;
  const corners = [['back', R.x0, R.y0], ['right', R.x1 - w, R.y0], ['left', R.x0, R.y1 - d]].filter(([, x, y]) => { const n = { x0: x, y0: y, x1: x + w, y1: y + d }; return !R.open.some(o => { const [px, py] = edgeAt(R, o.edge, (o.a0 + o.a1) / 2, .5); return px > n.x0 - 3 && px < n.x1 + 3 && py > n.y0 - 3 && py < n.y1 + 3; }); });
  if (!corners.length) return; const [kind, x, y] = pick(r, corners); R.notch = { x0: x, y0: y, x1: x + w, y1: y + d, kind }; R.obs.push([x, y, x + w, y + d]); }
function notchFill(C, R) { const n = R.notch, A = C.A, r = C.r, z = R.z;
  if (n.kind === 'back') { const h = Math.min(rf(r, 4, 7), R.wallCap ? R.wallCap('x0') : 6); C.box({ x0: n.x0, y0: n.y0, x1: n.x1, y1: n.y1, z0: BOT, z1: z + Math.max(1.2, h), top: pick(r, A.roofs), sx: pick(r, A.facades), sy: pick(r, A.facades), wins: .45, lit: R.lit, vines: .5, shops: true, seed: R.i * 7 + 2 }); return; }
  const h = rf(r, .7, 1.1); C.box({ x0: n.x0, y0: n.y0, x1: n.x1, y1: n.y1, z0: BOT, z1: z + h, top: C.area === 'gardens' ? 'lawn' : 'mossTop', sx: A.parapet, sy: A.parapet, grime: false });
  const cx = (n.x0 + n.x1) / 2, cy = (n.y0 + n.y1) / 2; C.spr({ k: 'tree', x: n.kind === 'left' ? n.x0 + 1.5 : n.x1 - 1.5, y: n.y0 + 1.5, z: z + h, w: ri(r, 44, 60), h: ri(r, 50, 66), style: A.tree, seed: ri(r, 1, 999) });
  C.spr({ k: 'bush', x: cx, y: cy, z: z + h, w: 16, h: 7, style: A.bush, seed: ri(r, 1, 999) }); C.spr({ k: 'bench', x: n.kind === 'left' ? n.x1 - 1 : cx, y: n.kind === 'left' ? cy : n.y1 - 1, z: z + h }); }
// set-dressing kits: small scenes of life left behind, placed against a back edge
const KITS = { low: ['busker', 'cafe', 'laundry', 'tram'], terraces: ['laundry', 'crates', 'busker', 'cafe'], gardens: ['rehearsal', 'cafe', 'garden'], concert: ['rehearsal', 'tram', 'cafe'] };
function kit(C, R, name) { const r = C.r, z = R.z, A = C.A;
  const spot = (w, d) => { for (let t = 0; t < 20; t++) { const e = pick(r, ['x0', 'y0']), [a, b] = edgeRange(R, e); if (b - a < w + 2) continue; const p = rf(r, a + 1, b - 1 - w); if (openOn(R, e).some(o => p + w > o.a0 - 1.2 && p < o.a1 + 1.2)) continue; const box = e === 'x0' ? { x0: R.x0 + .4, y0: p, x1: R.x0 + .4 + d, y1: p + w } : { x0: p, y0: R.y0 + .4, x1: p + w, y1: R.y0 + .4 + d }; if (R.obs.some(o => o[0] < box.x1 && o[2] > box.x0 && o[1] < box.y1 && o[3] > box.y0)) continue; R.obs.push([box.x0, box.y0, box.x1, box.y1]); return Object.assign(box, { e }); } return null; };
  const at = (b, u, v) => b.e === 'x0' ? [b.x0 + v, b.y0 + u] : [b.x0 + u, b.y0 + v];
  if (name === 'busker') { const b = spot(3.4, 2.2); if (!b) return; for (const [k, u, v] of [['speakerPole', .4, .4], ['amp', 1.2, .6], ['stand', 2, 1.2], ['caseOpen', 2.6, 1.7]]) { const [x, y] = at(b, u, v); C.spr({ k, x, y, z }); } const [cx, cy] = at(b, 1.7, 1.6); decal(C, R, cx, cy, 1.2, 1, 'chalk'); }
  else if (name === 'cafe') { const b = spot(5, 2.6); if (!b) return; for (let k = 0; k < 3; k++) { const [x, y] = at(b, .8 + k * 1.7, 1.2); C.spr({ k: 'table', x, y, z }); const [x2, y2] = at(b, .3 + k * 1.7, 1.7); C.spr({ k: 'chair', x: x2, y: y2, z }); } }
  else if (name === 'laundry') { const b = spot(6, 1); if (!b) return; const [x0, y0] = at(b, 0, .3), [x1, y1] = at(b, 6, .3); C.wires.push({ pts: [[x0, y0, z + 2.4], [x1, y1, z + 2.4]], sag: .35, c: 'tw1' }); for (let k = 1; k < 6; k++) { const t = k / 6, px = x0 + (x1 - x0) * t, py = y0 + (y1 - y0) * t, pz = z + 2.4 - .35 * 4 * t * (1 - t); C.spr({ k: 'cloth' + (1 + (k + R.i) % 4), x: px, y: py, z: pz, hang: true, dz: .1 }); } C.spr({ k: 'pot', x: x0 + .3, y: y0 + .3, z }); }
  else if (name === 'crates') { const b = spot(3, 1.8); if (!b) return; for (const [k, u, v, zz] of [['crate', .5, .5, 0], ['crate', 1.2, .5, 0], ['crate', .8, .5, .22], ['barrel', 2.2, .8, 0], ['barrel', 2.6, 1.3, 0]]) { const [x, y] = at(b, u, v); C.spr({ k, x, y, z: z + zz }); } }
  else if (name === 'rehearsal') { const b = spot(6, 4); if (!b) return; const [px, py] = at(b, 3, 3.3); C.spr({ k: 'podium', x: px, y: py, z }); for (let k = 0; k < 7; k++) { const a = Math.PI * (k / 6), [x, y] = at(b, 3 + Math.cos(a) * 2.6, 3.3 - Math.sin(a) * 2.6); C.spr({ k: 'chair', x, y, z }); if (k % 2) C.spr({ k: 'stand', x: x + (b.e === 'x0' ? .4 : 0), y: y + (b.e === 'x0' ? 0 : .4), z }); } }
  else if (name === 'garden') { const b = spot(4, 2); if (!b) return; C.box({ x0: b.x0, y0: b.y0, x1: b.x1, y1: b.y1, z0: z, z1: z + .45, top: 'flowerbed', sx: 'hedge', sy: 'hedge', grime: false }); }
  else if (name === 'tram') { const len = 7.5; const b = spot(len + 1, 2.6); if (!b) return; const t = b.e === 'x0' ? { x0: b.x0 + .2, y0: b.y0 + .5, x1: b.x0 + 2.6, y1: b.y0 + .5 + len } : { x0: b.x0 + .5, y0: b.y0 + .2, x1: b.x0 + .5 + len, y1: b.y0 + 2.6 };
    C.box(Object.assign({}, t, { z0: z, z1: z + .4, top: 'stoneTop', sx: 'riser', sy: 'riser', grime: false })); C.box(Object.assign({}, t, { z0: z + .4, z1: z + 3, top: 'roofTar', sx: 'tramSide', sy: 'tramSide', grime: false })); C.spr({ k: 'bush', x: (t.x0 + t.x1) / 2, y: (t.y0 + t.y1) / 2, z: z + 3, w: 18, h: 6, style: A.bush, seed: R.i }); R.feature = (R.feature ? R.feature + ', ' : '') + 'a stopped tram'; }
}
function kits(C, R, n) { const list = (KITS[C.area] || KITS.low).slice(); for (let k = 0; k < n && list.length; k++) kit(C, R, list.splice(Math.floor(C.r() * list.length), 1)[0]); }
function parapets(C, R, h, edges) {
  h = h || .55; const A = C.A;
  for (const e of edges || ['x1', 'y1']) for (const [a, b] of freeSegs(R, e, 0)) {
    const z = R.floor ? zAt(R, ...edgeAt(R, e, (a + b) / 2, .2)) : R.z;
    if (C.groundAt && !R.indoor && R.type !== 'bridge') { let open = true; for (let q = 0; q <= 4 && open; q++) { const p = a + (b - a) * (q + .5) / 5, [x, y] = edgeAt(R, e, p, -1); const g = C.groundAt(x, y); if (g == null || Math.abs(g - z) > .3) open = false; }
      if (open) { (R.veilSegs = R.veilSegs || []).push({ edge: e, a0: a, a1: b }); for (let p = a + 1.2; p < b - .6; p += 2.6) { const [x, y] = edgeAt(R, e, p, .2); C.box({ x0: x - .12, y0: y - .12, x1: x + .12, y1: y + .12, z0: z, z1: z + .75, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false, noShadow: true }); R.obs.push([x - .15, y - .15, x + .15, y + .15]); } continue; } }
    if (e === 'x1') C.box({ x0: R.x1 - .3, y0: a, x1: R.x1, y1: b, z0: z - .1, z1: z + h, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
    else if (e === 'y1') C.box({ x0: a, y0: R.y1 - .3, x1: b, y1: R.y1, z0: z - .1, z1: z + h, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
    else if (e === 'x0') C.box({ x0: R.x0, y0: a, x1: R.x0 + .3, y1: b, z0: z - .1, z1: z + h, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
    else C.box({ x0: a, y0: R.y0, x1: b, y1: R.y0 + .3, z0: z - .1, z1: z + h, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
  }
}
function lamp(C, R, x, y, z, lit) { C.spr({ k: 'lamp', x, y, z, h: 58, lit }); if (lit) C.light(x, y + .1, z + 3.2, SODIUM, 1.4, 2.8); R.obs.push([x - .2, y - .2, x + .2, y + .2]); }
function backDress(C, R, opts) { // benches, planters and lamps backed against the back edges that aren't exits
  const r = C.r, A = C.A; opts = opts || {};
  for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, 1.2)) {
    let p = a + rf(r, .5, 2);
    while (p < b - 1.5) {
      const roll = r(), [x, y] = edgeAt(R, e, p, .9), z = zAt(R, x, y);
      if (roll < .34 && C.det >= 1) { const w = rf(r, 1.6, 2.6); const pb = e === 'x0' ? { x0: R.x0 + .3, y0: p, x1: R.x0 + 1.4, y1: p + w } : { x0: p, y0: R.y0 + .3, x1: p + w, y1: R.y0 + 1.4 };
        solid(C, R, Object.assign(pb, { z0: z - .1, z1: z + .5, top: 'soil', sx: A.trim, sy: A.trim, grime: false }));
        if (r() < (opts.trees == null ? .55 : opts.trees)) C.spr({ k: 'tree', x: (pb.x0 + pb.x1) / 2, y: (pb.y0 + pb.y1) / 2, z: z + .5, w: ri(r, 40, 60), h: ri(r, 48, 66), style: A.tree, seed: ri(r, 1, 999) });
        else C.spr({ k: 'bush', x: (pb.x0 + pb.x1) / 2, y: (pb.y0 + pb.y1) / 2, z: z + .5, w: ri(r, 12, 18), h: ri(r, 5, 8), style: A.bush, seed: ri(r, 1, 999) });
        p += w + rf(r, 1.5, 3.5); }
      else if (roll < .6) { C.spr({ k: 'bench', x, y, z }); R.obs.push([x - .7, y - .3, x + .7, y + .3]); p += rf(r, 3, 5); }
      else if (roll < .75) { lamp(C, R, x, y, z, R.lampsLit); p += rf(r, 3, 5); }
      else if (roll < .88 && C.det >= 1) { C.spr({ k: pick(r, AREA_PROPS[C.area] || ['bin', 'crate']), x, y, z }); p += rf(r, 2, 4); }
      else p += rf(r, 1.5, 3);
    }
  }
}
function frontLamps(C, R) { for (const e of ['x1', 'y1']) for (const [a, b] of freeSegs(R, e, 1)) { if (b - a < 6) continue; for (let p = a + 2; p < b - 1; p += rf(C.r, 7, 10)) { const [x, y] = edgeAt(R, e, p, .55); lamp(C, R, x, y, zAt(R, x, y), R.lampsLit); } } }
function decal(C, R, x, y, w, d, tex) { C.box({ x0: x - w / 2, y0: y - d / 2, x1: x + w / 2, y1: y + d / 2, z0: R.z - .02, z1: R.z + .004, top: tex, noShadow: true, grime: false }); }
function fountain(C, R, cx, cy, s) { const A = C.A, z = R.z, h = s / 2;
  for (const b of [[cx - h, cy - h, cx + h, cy - h + .3], [cx - h, cy + h - .3, cx + h, cy + h], [cx - h, cy - h + .3, cx - h + .3, cy + h - .3], [cx + h - .3, cy - h + .3, cx + h, cy + h - .3]]) C.box({ x0: b[0], y0: b[1], x1: b[2], y1: b[3], z0: z - .1, z1: z + .45, top: A.trim, sx: 'plaster', sy: 'plaster', grime: false });
  C.box({ x0: cx - h + .3, y0: cy - h + .3, x1: cx + h - .3, y1: cy + h - .3, z0: z - .6, z1: z + .25, top: 'pool', grime: false, pool: true });
  C.box({ x0: cx - .3, y0: cy - .3, x1: cx + .3, y1: cy + .3, z0: z, z1: z + .7, top: A.trim, sx: 'stoneTop', sy: 'stoneTop' }); C.spr({ k: 'horn', x: cx, y: cy, z: z + .7 });
  R.obs.push([cx - h, cy - h, cx + h, cy + h]); }

function floorDress(C, R) { const A = C.A, r = C.r, z = R.z; if (R.floor) return;
  if (A.floor === 'paving' || A.floor === 'gravel') for (const [x0, y0, x1, y1] of [[R.x0 + .6, R.y0 + .6, R.x1 - .6, R.y0 + 1.1], [R.x0 + .6, R.y1 - 1.1, R.x1 - .6, R.y1 - .6], [R.x0 + .6, R.y0 + 1.1, R.x0 + 1.1, R.y1 - 1.1], [R.x1 - 1.1, R.y0 + 1.1, R.x1 - .6, R.y1 - 1.1]]) C.box({ x0, y0, x1, y1, z0: z - .02, z1: z + .003, top: A.floor === 'gravel' ? 'paving' : 'stoneTop', noShadow: true, grime: false });
  if (C.det >= 1) for (let k = 0; k < 3; k++) { const e = pick(r, ['x0', 'y0']), [a, b] = edgeRange(R, e), p = rf(r, a + 1, b - 4); if (openOn(R, e).some(o => p + 3 > o.a0 - 1 && p < o.a1 + 1)) continue;
    const [x, y] = edgeAt(R, e, p, rf(r, .6, 1.6)), w = rf(r, 1.6, 3.2), d = rf(r, 1, 2.2); C.box({ x0: x, y0: y, x1: x + (e === 'x0' ? d : w), y1: y + (e === 'x0' ? w : d), z0: z - .02, z1: z + .006, top: C.area === 'gardens' ? 'flowerbed' : 'mossTop', noShadow: true, grime: false });
    if (r() < .6) C.spr({ k: 'bush', x: x + .6, y: y + .6, z, w: ri(r, 8, 12), h: ri(r, 3, 5), style: C.A.bush, seed: ri(r, 1, 999) }); }
  if (C.det >= 2) for (let k = 0; k < 6; k++) { const x = rf(r, R.x0 + 1, R.x1 - 1), y = rf(r, R.y0 + 1, R.y1 - 1); if (free(R, x, y, .5)) C.spr({ k: pick(r, ['sheet', 'sheet2', 'cassette', 'cup', 'bird']), x, y, z, dz: -.2 }); }
}

function wornPath(C, R) { if (R.floor || !R.entryPt) return; const z = R.z, w = 1.5, tex = C.A.floor === 'gravel' ? 'paving' : C.area === 'concert' ? 'stoneTop' : 'worn';
  for (const o of R.open) { if (o.edge === R.entryEdge) continue; const m = (o.a0 + o.a1) / 2, [ex, ey] = edgeAt(R, o.edge, m, 1), [sx, sy] = R.entryPt;
    const seg = (x0, y0, x1, y1) => C.box({ x0: Math.min(x0, x1) - w / 2, y0: Math.min(y0, y1) - w / 2, x1: Math.max(x0, x1) + w / 2, y1: Math.max(y0, y1) + w / 2, z0: z - .02, z1: z + .002, top: tex, noShadow: true, grime: false });
    if (C.r() < .5) { seg(sx, sy, ex, sy); seg(ex, sy, ex, ey); } else { seg(sx, sy, sx, ey); seg(sx, ey, ex, ey); } } }
function carve(C, R, hole, dz, top) { // floor with a sunken (dz < 0) or raised (dz > 0) rectangle and a ring of steps
  const A = C.A, z = R.z;
  if (dz < 0) { for (const p of subtract({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1 }, [hole])) C.box({ x0: p.x0, y0: p.y0, x1: p.x1, y1: p.y1, z0: BOT, z1: z, top: A.floor, sx: A.retain, sy: A.retain, grime: false, seed: R.i * 13 + 1 });
    C.box(Object.assign({}, hole, { z0: BOT, z1: z + dz, top: top || A.floor, sx: 'riser', sy: 'riser', grime: false }));
    for (let k = 1; k < 3; k++) { const i = k * .45, hz = z + dz * (1 - k / 3); for (const b of [{ x0: hole.x0, y0: hole.y0, x1: hole.x1, y1: hole.y0 + i }, { x0: hole.x0, y0: hole.y1 - i, x1: hole.x1, y1: hole.y1 }, { x0: hole.x0, y0: hole.y0, x1: hole.x0 + i, y1: hole.y1 }, { x0: hole.x1 - i, y0: hole.y0, x1: hole.x1, y1: hole.y1 }]) C.box(Object.assign(b, { z0: z + dz - .1, z1: hz, top: A.trim, sx: 'riser', sy: 'riser', grime: false })); } }
  else { terrain(C, R); C.box(Object.assign({}, hole, { z0: z, z1: z + dz, top: top || A.trim, sx: 'riser', sy: 'riser', grime: false })); const s1 = { x0: hole.x1, y0: hole.y0, x1: hole.x1 + .45, y1: hole.y1 }, s2 = { x0: hole.x0, y0: hole.y1, x1: hole.x1 + .45, y1: hole.y1 + .45 }; for (const b of [s1, s2]) C.box(Object.assign(b, { z0: z, z1: z + dz / 2, top: A.trim, sx: 'riser', sy: 'riser', grime: false })); }
  const inner = { x0: hole.x0 + .9, y0: hole.y0 + .9, x1: hole.x1 - .9, y1: hole.y1 - .9 };
  R.floor = (x, y) => (x >= inner.x0 && x <= inner.x1 && y >= inner.y0 && y <= inner.y1) ? z + dz : (x >= hole.x0 && x <= hole.x1 && y >= hole.y0 && y <= hole.y1) ? z + dz / 2 : z; R.flatExit = true; }
const AREA_PROPS = { low: ['speakerPole', 'bin', 'bike', 'caseOpen'], terraces: ['pot', 'crate', 'barrel', 'bike', 'lantern'], gardens: ['bannerG', 'pot', 'chairRow', 'stand'], concert: ['bannerV', 'statue', 'stand', 'bannerV'] };

// indoor rooms are drawn as a cutaway: full walls on the back edges, stubs on the front, and a roof that
// only casts shadow (in the game the roof would fade while you are inside)
function indoorShell(C, R, o) { const A = C.A, z = R.z, h = Math.min(o.h, R.side ? 3.8 : o.h);
  // closed from outside; the player view cuts it away whenever you are inside or it would hide you
  R.closable = o.roof !== false; R.roofH = h; const open = 'o' + R.i, closed = 'c' + R.i, fac = pick(C.r, A.facades);
  if (!o.noTerrain) terrain(C, R, o.floor); R.indoor = true;
  for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, .2)) { if (e === 'x0') C.box({ x0: R.x0, y0: a, x1: R.x0 + .4, y1: b, z0: z, z1: z + h, top: A.trim, sx: o.wall, sy: A.parapet }); else C.box({ x0: a, y0: R.y0, x1: b, y1: R.y0 + .4, z0: z, z1: z + h, top: A.trim, sx: A.parapet, sy: o.wall }); }
  for (const e of ['x1', 'y1']) for (const [a, b] of freeSegs(R, e, .2)) {
    const stub = e === 'x1' ? { x0: R.x1 - .4, y0: a, x1: R.x1, y1: b } : { x0: a, y0: R.y1 - .4, x1: b, y1: R.y1 };
    C.box(Object.assign({}, stub, { z0: z, z1: z + .55, top: A.trim, sx: e === 'x1' ? fac : A.parapet, sy: e === 'y1' ? fac : A.parapet, grime: false, vis: R.closable ? open : undefined }));
    if (R.closable) C.box(Object.assign({}, stub, { z0: z, z1: z + h, top: A.trim, sx: e === 'x1' ? fac : A.parapet, sy: e === 'y1' ? fac : A.parapet, wins: .45, shops: true, lit: R.lit, vis: closed })); }
  for (const [x, y] of [[R.x1 - .5, R.y1 - .5], [R.x0, R.y1 - .5], [R.x1 - .5, R.y0]]) { const front = x === R.x1 - .5 && y === R.y1 - .5; C.box({ x0: x, y0: y, x1: x + .5, y1: y + .5, z0: z, z1: z + (front ? 1.2 : h), top: A.trim, sx: A.parapet, sy: A.parapet, grime: false, vis: front && R.closable ? open : undefined }); }
  if (o.roof !== false) { C.box({ x0: R.x0 - .2, y0: R.y0 - .2, x1: R.x1 + .2, y1: R.y1 + .2, z0: z + h, z1: z + h + .3, shadowOnly: true, top: 'roofTar', vis: R.closable ? open : undefined });
    if (R.closable) C.box({ x0: R.x0 - .2, y0: R.y0 - .2, x1: R.x1 + .2, y1: R.y1 + .2, z0: z + h, z1: z + h + .35, top: pick(C.r, A.roofs), sx: A.trim, sy: A.trim, grime: false, vis: closed }); }
  for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, .1)) R.obs.push(e === 'x0' ? [R.x0, a, R.x0 + .45, b] : [a, R.y0, b, R.y0 + .45]);
  for (let k = 0; k < 4; k++) { const x = R.x0 + (R.x1 - R.x0) * (k % 2 ? .7 : .3), y = R.y0 + (R.y1 - R.y0) * (k < 2 ? .3 : .7); C.light(x, y, z + 2.6, WARM, 2.2, 3.8); }
}
function cornerSpot(R, w, d) { for (const [x, y] of [[R.x0 + .5, R.y0 + .5], [R.x1 - w - .5, R.y0 + .5], [R.x0 + .5, R.y1 - d - .5]]) { const b = { x0: x, y0: y, x1: x + w, y1: y + d }; if (R.open.some(o => { const [px, py] = edgeAt(R, o.edge, (o.a0 + o.a1) / 2, .5); return px > b.x0 - 2.5 && px < b.x1 + 2.5 && py > b.y0 - 2.5 && py < b.y1 + 2.5; })) continue; if (R.obs.some(q => q[0] < b.x1 && q[2] > b.x0 && q[1] < b.y1 && q[3] > b.y0)) continue; return b; } return null; }
function backRun(R, e, len, d) { const [a, b] = edgeRange(R, e); for (let t = 0; t < 12; t++) { const p = a + 1 + Math.random() * 0 + (b - a - 2 - len) * (t / 11); const box = e === 'x0' ? { x0: R.x0 + .4, y0: p, x1: R.x0 + .4 + d, y1: p + len } : { x0: p, y0: R.y0 + .4, x1: p + len, y1: R.y0 + .4 + d }; if (openOn(R, e).some(o => p + len > o.a0 - 1 && p < o.a1 + 1)) continue; if (R.obs.some(q => q[0] < box.x1 && q[2] > box.x0 && q[1] < box.y1 && q[3] > box.y0)) continue; return box; } return null; }

// ---------- room builders ----------
const BUILD = {
  plaza(C, R) { const r = C.r, v = r(), cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2;
    if (v >= .7 && v < .86) { const h = Math.min(R.x1 - R.x0, R.y1 - R.y0) * .22; carve(C, R, { x0: cx - h, y0: cy - h, x1: cx + h, y1: cy + h }, -.6, 'mosaic'); C.spr({ k: 'bell', x: cx, y: cy, z: R.z - .6 }); R.feature = 'sunken court (an echo of the amphitheater)'; }
    else if (v >= .86) { const s = 5.2, fx = R.x1 - s - 1.6, fy = R.y1 - s - 1.6; if (!R.open.some(o => o.edge === 'x1' || o.edge === 'y1') || true) { carve(C, R, { x0: fx, y0: fy, x1: fx + s, y1: fy + s }, .45, 'boards'); R.obs.push([fx, fy, fx + s, fy + s]); } R.feature = 'raised dais'; C.spr({ k: 'speakers', x: fx + .8, y: fy + .8, z: R.z + .45 }); C.spr({ k: 'stand', x: fx + 2.5, y: fy + 2, z: R.z + .45 }); }
    else terrain(C, R);
    parapets(C, R); kits(C, R, C.det >= 2 ? 2 : 1); backDress(C, R); frontLamps(C, R); floorDress(C, R); if (!R.floor) wornPath(C, R);
    if (v < .28) fountain(C, R, cx, cy, 4); else if (v < .48) { solid(C, R, { x0: cx - .6, y0: cy - .6, x1: cx + .6, y1: cy + .6, z0: R.z, z1: R.z + 1.1, top: C.A.trim, sx: 'stoneTop', sy: 'plaque' }); C.spr({ k: 'statue', x: cx, y: cy, z: R.z + 1.1 }); }
    else if (v < .6) decal(C, R, cx, cy, 6, 6, 'mosaic');
    else if (v < .7) { solid(C, R, { x0: cx - .1, y0: cy - 1.2, x1: cx + .1, y1: cy - 1, z0: R.z, z1: R.z + 2.6, sx: 'boards', sy: 'boards', top: 'boards' }); solid(C, R, { x0: cx - .1, y0: cy + 1, x1: cx + .1, y1: cy + 1.2, z0: R.z, z1: R.z + 2.6, sx: 'boards', sy: 'boards', top: 'boards' }); C.box({ x0: cx - .15, y0: cy - 1.2, x1: cx + .15, y1: cy + 1.2, z0: R.z + 2.6, z1: R.z + 2.8, top: 'boards', sx: 'boards', sy: 'boards' }); C.spr({ k: 'bell', x: cx, y: cy, z: R.z + 1.7 }); }
    if (!R.feature) R.feature = ['fountain', 'statue', 'mosaic', 'bell frame'][v < .28 ? 0 : v < .48 ? 1 : v < .6 ? 2 : 3]; },
  terrace(C, R) { terrain(C, R); parapets(C, R); kits(C, R, 1); backDress(C, R, { trees: .8 }); frontLamps(C, R); floorDress(C, R); wornPath(C, R); if (C.det >= 1) for (let k = 0; k < 2; k++) { const x = rf(C.r, R.x0 + 4, R.x1 - 4), y = rf(C.r, R.y0 + 4, R.y1 - 4); if (free(R, x, y, 2)) { solid(C, R, { x0: x - .9, y0: y - .9, x1: x + .9, y1: y + .9, z0: R.z, z1: R.z + .45, top: 'flowerbed', sx: C.A.trim, sy: C.A.trim }); } } },
  court(C, R) { terrain(C, R, C.area === 'gardens' ? 'paving' : C.A.floor); parapets(C, R, .9); const A = C.A, r = C.r;
    for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, .4)) { const h = Math.min(6.5, R.wallCap ? R.wallCap(e) : 6.5); if (h < 1.5) continue;
      if (e === 'x0') solid(C, R, { x0: R.x0, y0: a, x1: R.x0 + .7, y1: b, z0: R.z - .1, z1: R.z + h, top: A.trim, sx: pick(r, A.facades), sy: A.parapet, wins: .4, lit: R.lit, vines: .5, shops: true });
      else solid(C, R, { x0: a, y0: R.y0, x1: b, y1: R.y0 + .7, z0: R.z - .1, z1: R.z + h, top: A.trim, sx: A.parapet, sy: pick(r, A.facades), wins: .4, lit: R.lit, vines: .5, shops: true }); }
    kits(C, R, 1); backDress(C, R, { trees: .3 }); wornPath(C, R); const cx = rf(r, R.x0 + 4.5, R.x1 - 4.5), cy = rf(r, R.y0 + 4.5, R.y1 - 4.5); fountain(C, R, cx, cy, 3); R.feature = 'well-fountain'; },
  street(C, R) { const A = C.A, ax = R.axis, z = R.z; terrain(C, R, 'road');
    const W = ax === 'x' ? R.y1 - R.y0 : R.x1 - R.x0, sw = 2.2;
    const walk = s => ax === 'x' ? { x0: R.x0, x1: R.x1, y0: s ? R.y1 - sw : R.y0, y1: s ? R.y1 : R.y0 + sw } : { y0: R.y0, y1: R.y1, x0: s ? R.x1 - sw : R.x0, x1: s ? R.x1 : R.x0 + sw };
    for (const s of [0, 1]) C.box(Object.assign(walk(s), { z0: z - .1, z1: z + .15, top: 'paving', sx: A.trim, sy: A.trim, grime: false }));
    R.z += .0; parapets(C, R, .55); const r = C.r;
    // pavement life: lamps, kiosk, benches, bins (back pavement), lamps + bins (front)
    const L0 = ax === 'x' ? R.x0 : R.y0, L1 = ax === 'x' ? R.x1 : R.y1;
    for (let p = L0 + 2; p < L1 - 2; p += rf(r, 3, 5)) { const back = ax === 'x' ? [p, R.y0 + 1.1] : [R.x0 + 1.1, p], front = ax === 'x' ? [p, R.y1 - .8] : [R.x1 - .8, p];
      if (nearOpen(R, back[0], back[1], 1.5)) continue; const roll = r();
      if (roll < .25) lamp(C, R, back[0], back[1], z + .15, R.lampsLit); else if (roll < .45 && C.det >= 1) C.spr({ k: 'bench', x: back[0], y: back[1], z: z + .15 }); else if (roll < .55) { const k = ax === 'x' ? { x0: p - .8, x1: p + .8, y0: R.y0 + .2, y1: R.y0 + 1.6 } : { y0: p - .8, y1: p + .8, x0: R.x0 + .2, x1: R.x0 + 1.6 }; solid(C, R, Object.assign(k, { z0: z, z1: z + 2.1, top: 'kioskTop', sx: 'poster', sy: 'poster' })); p += 2; }
      else if (roll < .7 && C.det >= 2) C.spr({ k: pick(r, ['bin', 'crate']), x: back[0], y: back[1], z: z + .15 });
      if (!nearOpen(R, front[0], front[1], 1.5) && r() < .2) lamp(C, R, front[0], front[1], z + .15, R.lampsLit); }
    // crossing stripes
    const mid = (L0 + L1) / 2; for (let k = -2; k <= 2; k++) decal(C, R, ax === 'x' ? mid + k * .7 : (R.x0 + R.x1) / 2, ax === 'x' ? (R.y0 + R.y1) / 2 : mid + k * .7, ax === 'x' ? .35 : W - 2 * sw - .4, ax === 'x' ? W - 2 * sw - .4 : .35, 'stoneTop'); },
  market(C, R) { terrain(C, R); parapets(C, R); floorDress(C, R); wornPath(C, R); const A = C.A, r = C.r, z = R.z;
    for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, 1)) { for (let p = a + .5; p < b - 2; p += rf(r, 2.4, 3.2)) { const w = rf(r, 1.8, 2.2), st = e === 'x0' ? { x0: R.x0 + .2, x1: R.x0 + 1.2, y0: p, y1: p + w } : { x0: p, x1: p + w, y0: R.y0 + .2, y1: R.y0 + 1.2 };
        solid(C, R, Object.assign({}, st, { z0: z, z1: z + .95, top: 'boards', sx: 'boards', sy: 'boards' }));
        const tp = e === 'x0' ? { x0: R.x0, x1: R.x0 + 1.9, y0: p - .15, y1: p + w + .15 } : { x0: p - .15, x1: p + w + .15, y0: R.y0, y1: R.y0 + 1.9 };
        C.box(Object.assign(tp, { z0: z + 2.1, z1: z + 2.2, top: 'tarp', sx: 'tarp', sy: 'tarp', seed: ri(r, 0, 3), grime: false }));
        for (const q of [[tp.x0 + .1, tp.y0 + .1], [e === 'x0' ? tp.x1 - .15 : tp.x1 - .15, e === 'x0' ? tp.y1 - .15 : tp.y1 - .15]]) C.box({ x0: q[0], y0: q[1], x1: q[0] + .08, y1: q[1] + .08, z0: z, z1: z + 2.1, sx: 'boards', sy: 'boards', grime: false, noShadow: true });
        if (C.det >= 1 && r() < .6) C.spr({ k: pick(r, ['crate', 'barrel', 'crate']), x: e === 'x0' ? R.x0 + 1.7 : p + w / 2, y: e === 'x0' ? p + w / 2 : R.y0 + 1.7, z });
        if (r() < .4) C.spr({ k: 'lantern', x: e === 'x0' ? R.x0 + 1.8 : p + w / 2, y: e === 'x0' ? p + w / 2 : R.y0 + 1.8, z: z + 2.05, hang: true }); } }
    if (C.det >= 1) { const cx = (R.x0 + R.x1) / 2 + rf(r, -2, 2), cy = (R.y0 + R.y1) / 2 + rf(r, -2, 2); solid(C, R, { x0: cx - 1, y0: cy - .5, x1: cx + 1, y1: cy + .5, z0: z, z1: z + .9, top: 'boards', sx: 'boards', sy: 'boards' }); C.spr({ k: 'crate', x: cx + .6, y: cy + .9, z }); }
    frontLamps(C, R); R.lights.push(1); },
  water(C, R) { const r = C.r, z = R.z, A = C.A, ax = r() < .5 ? 'x' : 'y', n = 2, w = 1.5;
    const L0 = ax === 'x' ? R.x0 + 2 : R.y0 + 2, L1 = ax === 'x' ? R.x1 - 2 : R.y1 - 2, chans = [];
    for (let k = 0; k < n; k++) { const c = ax === 'x' ? R.y0 + (R.y1 - R.y0) * (k + 1) / (n + 1) : R.x0 + (R.x1 - R.x0) * (k + 1) / (n + 1); chans.push(Object.assign(ax === 'x' ? { x0: L0, x1: L1, y0: c - w / 2, y1: c + w / 2 } : { y0: L0, y1: L1, x0: c - w / 2, x1: c + w / 2 }, { c })); }
    for (const p of subtract({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1 }, chans)) C.box({ x0: p.x0, y0: p.y0, x1: p.x1, y1: p.y1, z0: BOT, z1: z, top: A.floor, sx: A.retain, sy: A.retain, grime: false, seed: R.i * 13 + 1 });
    for (const ch of chans) { C.box({ x0: ch.x0, y0: ch.y0, x1: ch.x1, y1: ch.y1, z0: BOT, z1: z - .45, top: 'pool', sx: 'riser', sy: 'riser', grime: false, pool: true }); R.low.push(ch);
      for (const t of [.3, .7]) { const p = L0 + (L1 - L0) * t + rf(r, -1, 1), br = ax === 'x' ? { x0: p - .8, x1: p + .8, y0: ch.c - w / 2 - .25, y1: ch.c + w / 2 + .25 } : { y0: p - .8, y1: p + .8, x0: ch.c - w / 2 - .25, x1: ch.c + w / 2 + .25 }; C.box(Object.assign(br, { z0: z - .15, z1: z + .12, top: 'boards', sx: 'boards', sy: 'boards', grime: false })); (R.bridges = R.bridges || []).push(Object.assign({}, br)); }
      if (C.det >= 1) for (let q = 0; q < 3; q++) { const p = rf(r, L0 + 1, L1 - 1); C.spr({ k: 'bush', x: ax === 'x' ? p : ch.c, y: ax === 'x' ? ch.c : p, z: z - .45, w: 6, h: 3, style: 'leaf', seed: ri(r, 1, 99) }); } }
    parapets(C, R); backDress(C, R, { trees: .6 }); R.waterAxis = ax; R.feature = 'two channels, four footbridges'; },
  rooftops(C, R) { const r = C.r, A = C.A, z = R.z, g = 1.1; let mx = (R.x0 + R.x1) / 2 + rf(r, -1.5, 1.5), my = (R.y0 + R.y1) / 2 + rf(r, -1.5, 1.5);
    // keep the gaps between roofs clear of every opening, so each doorway lands on a roof
    for (let t = 0; t < 12; t++) { const bad = R.open.some(o => o.edge[0] === 'x' ? (o.a0 - 1.2 < my + g && o.a1 + 1.2 > my - g) : (o.a0 - 1.2 < mx + g && o.a1 + 1.2 > mx - g)); if (!bad) break; mx = rf(r, R.x0 + 3, R.x1 - 3); my = rf(r, R.y0 + 3, R.y1 - 3); }
    const parts = [[R.x0, R.y0, mx - g / 2, my - g / 2], [mx + g / 2, R.y0, R.x1, my - g / 2], [R.x0, my + g / 2, mx - g / 2, R.y1], [mx + g / 2, my + g / 2, R.x1, R.y1]];
    const hs = [0, .6, .6, 1.2].sort(() => r() - .5); R.roofs = [];
    // the pit between roofs
    C.box({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1, z0: BOT, z1: z - 4, top: 'roofTar', sx: A.retain, sy: A.retain });
    parts.forEach((p, k) => { const h = hs[k]; const keepEntry = R.open.some(o => { const [ex, ey] = edgeAt(R, o.edge, (o.a0 + o.a1) / 2, .5); return ex >= p[0] && ex <= p[2] && ey >= p[1] && ey <= p[3]; }); const zz = keepEntry ? z : z + h;
      C.box({ x0: p[0], y0: p[1], x1: p[2], y1: p[3], z0: BOT, z1: zz, top: 'roofTar', sx: pick(r, A.facades), sy: pick(r, A.facades), wins: .3, lit: R.lit, grime: false }); R.roofs.push({ x0: p[0], y0: p[1], x1: p[2], y1: p[3], z: zz });
      if (C.det >= 1 && r() < .7) { const ax = rf(r, p[0] + 1, p[2] - 2), ay = rf(r, p[1] + 1, p[3] - 2); if (!nearOpen(R, ax, ay, 2)) solid(C, R, { x0: ax, y0: ay, x1: ax + .9, y1: ay + .6, z0: zz, z1: zz + .6, top: 'stoneTop', sx: 'ac', sy: 'plaster' }); } });
    R.floor = (x, y) => { for (const q of R.roofs) if (x >= q.x0 && x <= q.x1 && y >= q.y0 && y <= q.y1) return q.z; return z - 4; };
    // planks and little steps across the gaps
    R.planks = [];
    for (const [x0, y0, x1, y1] of [[mx - g / 2 - .1, my - 4, mx + g / 2 + .1, my - 2.8], [mx - g / 2 - .1, my + 2.8, mx + g / 2 + .1, my + 4], [mx - 4, my - g / 2 - .1, mx - 2.8, my + g / 2 + .1], [mx + 2.8, my - g / 2 - .1, mx + 4, my + g / 2 + .1]]) {
      C.box({ x0, y0, x1, y1, z0: z + .45, z1: z + .6, top: 'boards', sx: 'boards', sy: 'boards', grime: false, noShadow: false }); R.planks.push({ x0, y0, x1, y1, z: z + .6 }); }
    R.feature = 'four roofs, ' + R.roofs.map(q => '+' + (q.z - z).toFixed(1)).join(' ');
    parapets(C, R, .5);
    if (C.det >= 1) { const w = { pts: [[R.x0 + .5, R.y0 + .5, z + 3], [R.x0 + .5, R.y1 - 1, z + 2.6]], sag: .5, c: 'tw1' }; C.wires.push(w); } },
  ledge(C, R) { const r = C.r, A = C.A, ax = R.axis, n = 3, rise = R.rise / (n - 1) * 2 / 3, L0 = ax === 'x' ? R.x1 : R.y1, Lspan = ax === 'x' ? R.x1 - R.x0 : R.y1 - R.y0, seg = Lspan / n, z = R.z;
    // segments climb toward the back (−axis); each starts with three steps
    R.segs = [];
    for (let k = 0; k < n; k++) { const a = L0 - seg * (k + 1), b = L0 - seg * k, zz = z + rise * k; R.segs.push([a, b, zz]);
      C.box(Object.assign(ax === 'x' ? { x0: a, x1: b, y0: R.y0, y1: R.y1 } : { y0: a, y1: b, x0: R.x0, x1: R.x1 }, { z0: BOT, z1: zz, top: C.A.floor, sx: A.retain, sy: A.retain, grime: false, seed: R.i * 7 + k }));
      if (k > 0) for (let s = 0; s < 3; s++) { const p = b - (s + 1) * .45, st = ax === 'x' ? { x0: p, x1: p + .45, y0: R.y0, y1: R.y1 } : { y0: p, y1: p + .45, x0: R.x0, x1: R.x1 }; C.box(Object.assign(st, { z0: BOT, z1: z + rise * (k - 1) + rise * (s + 1) / 3, top: A.trim, sx: 'riser', sy: 'riser', grime: false })); } }
    R.floor = (x, y) => { const u = ax === 'x' ? x : y; for (const [a, b, zz] of R.segs) if (u >= a - .01 && u <= b + .01) return zz; return z; };
    R.zTop = z + rise * (n - 1);
    // the wall on the back side, low parapet on the camera side
    const back = ax === 'x' ? 'y0' : 'x0', front = ax === 'x' ? 'y1' : 'x1';
    for (const [a, b, zz] of R.segs) { const cap = R.wallCap ? R.wallCap(back) : 6; const h = Math.min(5.5, cap); if (h > 1.2 && !openOn(R, back).some(o => o.a1 > a && o.a0 < b))
        C.box(Object.assign(ax === 'x' ? { x0: a, x1: b, y0: R.y0 - .8, y1: R.y0 } : { y0: a, y1: b, x0: R.x0 - .8, x1: R.x0 }, { z0: zz - .1, z1: zz + h, top: A.trim, sx: pick(r, A.facades), sy: pick(r, A.facades), wins: .35, lit: R.lit, vines: .6 })); }
    parapets(C, R, .6, [front]);
    for (const [a, b, zz] of R.segs) { const p = (a + b) / 2 + rf(r, -1, 1), [x, y] = ax === 'x' ? [p, R.y0 + .6] : [R.x0 + .6, p]; if (C.det >= 1 && r() < .7) C.spr({ k: 'bush', x, y, z: zz, w: 12, h: 6, style: A.bush, seed: ri(r, 1, 99) }); else lamp(C, R, x, y, zz, R.lampsLit); } },
  stairhall(C, R) { const r = C.r, A = C.A, ax = R.axis, z = R.z, L0 = ax === 'x' ? R.x1 : R.y1, span = ax === 'x' ? R.x1 - R.x0 : R.y1 - R.y0;
    const land = 3.2, nFl = 2, flRun = (span - land * (nFl + 1)) / nFl, steps = Math.max(4, Math.floor(flRun / .55)), riseFl = R.rise / nFl; R.segs = []; let u = L0, zz = z;
    for (let f = 0; f <= nFl; f++) { const a = u - land; C.box(Object.assign(ax === 'x' ? { x0: a, x1: u, y0: R.y0, y1: R.y1 } : { y0: a, y1: u, x0: R.x0, x1: R.x1 }, { z0: BOT, z1: zz, top: f % 2 ? A.trim : A.floor, sx: A.retain, sy: A.retain, grime: false })); R.segs.push([a, u, zz]); u = a;
      if (f < nFl) { const run = flRun / steps; for (let s = 0; s < steps; s++) { const b = u - run * s, a2 = b - run; C.box(Object.assign(ax === 'x' ? { x0: a2, x1: b, y0: R.y0, y1: R.y1 } : { y0: a2, y1: b, x0: R.x0, x1: R.x1 }, { z0: BOT, z1: zz + riseFl * (s + 1) / steps, top: A.trim, sx: 'riser', sy: 'riser', grime: false })); }
        R.segs.push([u - flRun, u, null]); u -= flRun; zz += riseFl; } }
    R.floor = (x, y) => { const q = ax === 'x' ? x : y; for (const [a, b, h] of R.segs) if (q >= a - .01 && q <= b + .01) return h == null ? null : h; return z; };
    R.zTop = z + R.rise;
    // balustrades: low on both sides, broken on landings for planters
    const front = ax === 'x' ? 'y1' : 'x1';
    for (const [a, b, h] of R.segs) { if (h == null) continue; for (const side of [front]) { const pb = ax === 'x' ? { x0: a, x1: b, y0: R.y1 - .3, y1: R.y1 } : { y0: a, y1: b, x0: R.x1 - .3, x1: R.x1 }; C.box(Object.assign(pb, { z0: h - .1, z1: h + .6, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false })); }
      const p = (a + b) / 2, [x, y] = ax === 'x' ? [p, R.y0 + .7] : [R.x0 + .7, p]; if (C.det >= 1) { solid(C, R, { x0: x - .6, y0: y - .6, x1: x + .6, y1: y + .6, z0: h, z1: h + .5, top: 'soil', sx: A.trim, sy: A.trim }); C.spr({ k: 'bush', x, y, z: h + .5, w: 14, h: 7, style: A.bush, seed: ri(r, 1, 99) }); } else lamp(C, R, x, y, h, R.lampsLit); } },
  bridge(C, R) { const r = C.r, A = C.A, ax = R.axis, z = R.z; C.box({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1, z0: z - 1.1, z1: z, top: C.area === 'concert' ? 'stoneTop' : 'boards', sx: A.retain, sy: A.retain, grime: false });
    const L0 = ax === 'x' ? R.x0 : R.y0, L1 = ax === 'x' ? R.x1 : R.y1;
    for (const t of [.33, .67]) { const p = L0 + (L1 - L0) * t; C.box(Object.assign(ax === 'x' ? { x0: p - .7, x1: p + .7, y0: R.y0 + .6, y1: R.y1 - .6 } : { y0: p - .7, y1: p + .7, x0: R.x0 + .6, x1: R.x1 - .6 }, { z0: BOT, z1: z - 1.1, sx: A.retain, sy: A.retain, top: A.trim })); }
    const sides = ax === 'x' ? ['y0', 'y1'] : ['x0', 'x1']; parapets(C, R, .65, sides);
    for (const e of sides) for (let p = L0 + 3; p < L1 - 2; p += 6) { const [x, y] = edgeAt(R, e, p, .15); lamp(C, R, x, y, z + .65, R.lampsLit); }
    R.void = true; },
  overlook(C, R) { terrain(C, R); const back = R.open.some(o => o.edge === 'x0') ? 'y0' : 'x0'; parapets(C, R, .6, ['x1', 'y1', back]); R.view = back; const r = C.r;
    const [tx, ty] = edgeAt(R, back, (edgeRange(R, back)[0] + edgeRange(R, back)[1]) / 2, .9); C.spr({ k: 'telescope', x: tx, y: ty, z: R.z }); for (const d of [-3, 3]) { const [bx, by] = back === 'x0' ? [tx + 1.6, ty + d] : [tx + d, ty + 1.6]; C.spr({ k: 'bench', x: bx, y: by, z: R.z }); }
    backDress(C, R, { trees: .5 }); },
  buskers(C, R) { terrain(C, R); parapets(C, R); frontLamps(C, R); const A = C.A, z = R.z, e = openOn(R, 'x0').length ? 'y0' : 'x0', [a, b] = edgeRange(R, e), m = (a + b) / 2, r = C.r;
    const st = e === 'y0' ? { x0: m - 2.4, x1: m + 2.4, y0: R.y0 + .2, y1: R.y0 + 2.8 } : { y0: m - 2.4, y1: m + 2.4, x0: R.x0 + .2, x1: R.x0 + 2.8 };
    solid(C, R, Object.assign({}, st, { z0: z - .1, z1: z + .35, top: 'boards', sx: 'boards', sy: 'boards' }));
    const pi = e === 'y0' ? { x0: m - .9, x1: m + .9, y0: R.y0 + .3, y1: R.y0 + .9 } : { y0: m - .9, y1: m + .9, x0: R.x0 + .3, x1: R.x0 + .9 };
    C.box(Object.assign(pi, { z0: z + .35, z1: z + 1.65, top: 'lacquer', sx: e === 'y0' ? 'lacquer' : 'pianoFront', sy: e === 'y0' ? 'pianoFront' : 'lacquer' }));
    const sp = (dx, dy, k) => C.spr({ k, x: e === 'y0' ? m + dx : R.x0 + 1.6 + dy, y: e === 'y0' ? R.y0 + 1.6 + dy : m + dx, z: z + .35 });
    sp(-1.6, .6, 'stand'); sp(1.7, .2, 'drum'); if (C.det >= 1) { sp(1.2, .9, 'stand'); sp(-2, -.2, 'amp'); C.spr({ k: 'caseOpen', x: e === 'y0' ? m - 1 : R.x0 + 4, y: e === 'y0' ? R.y0 + 4 : m - 1, z }); }
    decal(C, R, e === 'y0' ? m + 3.5 : R.x0 + 5, e === 'y0' ? R.y0 + 5 : m + 3.5, 1.4, 1.2, 'chalk'); backDress(C, R, { trees: .4 }); R.feature = 'stage + piano'; R.piano = [(pi.x0 + pi.x1) / 2, (pi.y0 + pi.y1) / 2]; },
  bandshell(C, R) { terrain(C, R, C.area === 'gardens' ? 'gravel' : C.A.floor); parapets(C, R); frontLamps(C, R); const A = C.A, z = R.z, r = C.r;
    // the stage goes in a corner well clear of every doorway, the back corner if it can
    const clear = (x, y) => !R.open.some(o => { const [px, py] = edgeAt(R, o.edge, (o.a0 + o.a1) / 2, 1); return px > x - 2.5 && px < x + 8 && py > y - 2.5 && py < y + 8; });
    const spot = [[R.x0 + .5, R.y0 + .5], [R.x1 - 6, R.y0 + .5], [R.x0 + .5, R.y1 - 6], [R.x1 - 6, R.y1 - 6]].find(([x, y]) => clear(x, y)) || [R.x0 + .5, R.y0 + .5];
    const cx = spot[0], cy = spot[1];
    solid(C, R, { x0: cx, y0: cy, x1: cx + 5.5, y1: cy + 5.5, z0: z - .1, z1: z + .5, top: 'boards', sx: A.trim, sy: A.trim });
    // the shell: a ring of piers behind the stage (back corner, so it never covers the floor)
    for (let k = 0; k <= 8; k++) { const a = k / 8 * Math.PI / 2, x = cx + Math.cos(a) * 5.2 - .35, y = cy + Math.sin(a) * 5.2 - .35, h = 3.8 + Math.sin(k / 8 * Math.PI) * 1.2;
      C.box({ x0: x - .35, y0: y - .35, x1: x + .35, y1: y + .35, z0: z, z1: z + h, top: A.trim, sx: 'plaster', sy: 'plaster', grime: false }); }
    C.box({ x0: cx, y0: cy, x1: cx + .5, y1: cy + .5, z0: z, z1: z + 5.4, top: A.trim, sx: 'plaster', sy: 'plaster' });
    for (const s of [0, 1]) for (let k = 0; k < 4; k++) { const x = s ? rf(r, R.x0 + 8, R.x1 - 2) : R.x1 - 2.2 - k * 1.1, y = s ? R.y1 - 2.2 - k * 1.1 : rf(r, R.y0 + 8, R.y1 - 2); if (free(R, x, y, .8) && !nearOpen(R, x, y, 2)) C.spr({ k: 'chairRow', x, y, z }); }
    C.spr({ k: 'harp', x: cx + 2, y: cy + 2.2, z: z + .5 }); C.spr({ k: 'stand', x: cx + 3.2, y: cy + 1.4, z: z + .5 }); R.feature = 'shell stage'; },
  melody(C, R) { terrain(C, R, C.area === 'concert' ? 'marbleTile' : 'paving'); parapets(C, R, .8); const A = C.A, z = R.z, e = openOn(R, 'x0').length ? 'y0' : 'x0', [a, b] = edgeRange(R, e), m = (a + b) / 2;
    const door = e === 'y0' ? { x0: m - 1.6, x1: m + 1.6, y0: R.y0 - .4, y1: R.y0 + .4 } : { y0: m - 1.6, y1: m + 1.6, x0: R.x0 - .4, x1: R.x0 + .4 };
    C.box(Object.assign({}, door, { z0: z, z1: z + 4, top: A.trim, sx: 'staveStone', sy: 'staveStone' }));
    for (const s of [-1, 1]) { const c = m + s * 2.2, col = e === 'y0' ? { x0: c - .4, x1: c + .4, y0: R.y0 - .4, y1: R.y0 + .5 } : { y0: c - .4, y1: c + .4, x0: R.x0 - .4, x1: R.x0 + .5 }; C.box(Object.assign(col, { z0: z, z1: z + 4.8, top: A.trim, sx: 'column', sy: 'column' })); }
    const [px, py] = edgeAt(R, e, m, 3.2); C.spr({ k: 'pedestal', x: px, y: py, z }); C.light(px, py, z + 1.2, JADE, .9, 1.6); R.feature = 'etched door'; backDress(C, R, { trees: .2 }); },
  safe(C, R) { const A = C.A, z = R.z, r = C.r, kinds = { low: 'Recording studio', terraces: 'Record shop', gardens: 'Glasshouse', concert: 'Luthier' }; R.feature = kinds[C.area];
    C.box({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1, z0: BOT, z1: z, top: C.area === 'gardens' ? 'paving' : 'boards', sx: A.retain, sy: A.retain, grime: false });
    decal(C, R, (R.x0 + R.x1) / 2, (R.y0 + R.y1) / 2, (R.x1 - R.x0) * .5, (R.y1 - R.y0) * .5, C.area === 'gardens' ? 'lawn' : 'rug');
    const wall = C.area === 'gardens' ? 'glassWall' : 'plasterWarm';
    const wt = { low: 'foam', terraces: 'records', gardens: 'glass', concert: 'timber' }[C.area] || 'plasterWarm';
    for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, .2)) { const h = 3.6; if (e === 'x0') C.box({ x0: R.x0, y0: a, x1: R.x0 + .4, y1: b, z0: z, z1: z + h, top: A.trim, sx: wt, sy: 'plasterWarm' }); else C.box({ x0: a, y0: R.y0, x1: b, y1: R.y0 + .4, z0: z, z1: z + h, top: A.trim, sx: 'plasterWarm', sy: wt }); }
    for (const [x, y, k] of [[R.x0 + .7, R.y1 - 1.5, 'pot'], [R.x1 - 1.4, R.y0 + .8, 'speakers'], [R.x1 - 2.4, R.y1 - 1.4, 'bench']]) C.spr({ k: C.area === 'gardens' && k === 'speakers' ? 'pot' : k, x, y, z });
    parapets(C, R, .45); // cutaway stubs of the front walls
    const bx = R.x0 + 1.4, by = R.y0 + 1.4;
    C.box({ x0: bx, y0: by + 2, x1: bx + 1, y1: by + 4.2, z0: z, z1: z + 1, top: 'modules', sx: 'modules', sy: 'boards' }); C.light(bx + .5, by + 3, z + 1.8, JADE, .7, 1.6);
    if (C.area === 'low') { C.box({ x0: bx + 2.5, y0: by, x1: bx + 5, y1: by + 1, z0: z, z1: z + .95, top: 'modules', sx: 'boards', sy: 'modules' }); C.box({ x0: bx + 5.4, y0: by - .9, x1: bx + 6.3, y1: by - .1, z0: z, z1: z + 1.6, top: 'stoneTop', sx: 'speaker', sy: 'speaker' }); C.spr({ k: 'couch', x: bx + 4, y: by + 5.5, z }); }
    else if (C.area === 'terraces') { for (let k = 0; k < 3; k++) C.box({ x0: bx + 2.5 + k * 2, y0: by + 2.5, x1: bx + 3.3 + k * 2, y1: by + 4.5, z0: z, z1: z + 1.3, top: 'boards', sx: 'records', sy: 'records' }); C.spr({ k: 'turntable', x: bx + 6, y: by + .2, z: z + .0 }); }
    else if (C.area === 'gardens') { for (let k = 0; k < 5; k++) C.spr({ k: 'bush', x: rf(r, R.x0 + 2, R.x1 - 2), y: rf(r, R.y0 + 2, R.y1 - 2), z, w: 16, h: 9, style: 'leaf', seed: k + 5 }); C.spr({ k: 'tree', x: R.x0 + 2.5, y: R.y0 + 6, z, w: 40, h: 50, style: 'leaf', seed: 3 }); }
    else { C.box({ x0: bx + 2.5, y0: by, x1: bx + 5.5, y1: by + 1.1, z0: z, z1: z + .95, top: 'boards', sx: 'boards', sy: 'boards' }); C.spr({ k: 'harp', x: bx + 6.5, y: by + .4, z }); C.spr({ k: 'guitarH', x: bx + 3.5, y: by - .1, z: z + 2.6, hang: true }); }
    for (const [x, y] of [[R.x0 + 3, R.y0 + 3], [R.x1 - 3, R.y0 + 4], [R.x0 + 4, R.y1 - 3]]) C.light(x, y, z + 2.4, WARM, 1.5, 2.6);
    R.warm = true; },
  grand(C, R) { terrain(C, R); parapets(C, R); kit(C, R, 'tram'); kits(C, R, 2); backDress(C, R, { trees: .7 }); frontLamps(C, R); floorDress(C, R); wornPath(C, R); const r = C.r, cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2;
    decal(C, R, cx, cy, 10, 10, 'mosaic'); fountain(C, R, cx, cy, 4.5);
    for (const [dx, dy] of [[-7, -7], [7, -7], [-7, 7], [7, 7]]) { const x = cx + dx, y = cy + dy; if (!free(R, x, y, 1.2) || nearOpen(R, x, y, 3)) continue; solid(C, R, { x0: x - .9, y0: y - .9, x1: x + .9, y1: y + .9, z0: R.z, z1: R.z + .5, top: 'soil', sx: C.A.trim, sy: C.A.trim }); C.spr({ k: 'tree', x, y, z: R.z + .5, w: 46, h: 56, style: C.A.tree, seed: ri(r, 1, 999) }); }
    const ct = { x0: R.x0 + .3, y0: R.y0 + .3, x1: R.x0 + 2.6, y1: R.y0 + 2.6 }; if (!nearOpen(R, R.x0 + 1.4, R.y0 + 1.4, 3) && !R.notch) { C.box(Object.assign(ct, { z0: R.z, z1: R.z + Math.max(3, Math.min(9, R.wallCap ? R.wallCap('x0') : 9)), top: C.A.trim, sx: 'clock', sy: 'clock', grime: false })); R.obs.push([ct.x0, ct.y0, ct.x1, ct.y1]); }
    R.feature = (R.feature ? R.feature + ', ' : '') + 'fountain, clock tower base'; },
  alley(C, R) { terrain(C, R); const A = C.A, r = C.r, z = R.z, ax = R.axis;
    for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, .3)) { const h = Math.min(6.5, R.wallCap ? R.wallCap(e) : 6.5); if (h < 1.5) continue; if (e === 'x0') solid(C, R, { x0: R.x0, y0: a, x1: R.x0 + .6, y1: b, z0: z - .1, z1: z + h, top: A.trim, sx: pick(r, A.facades), sy: A.parapet, wins: .45, lit: R.lit, vines: .5, shops: true }); else solid(C, R, { x0: a, y0: R.y0, x1: b, y1: R.y0 + .6, z0: z - .1, z1: z + h, top: A.trim, sx: A.parapet, sy: pick(r, A.facades), wins: .45, lit: R.lit, vines: .5, shops: true }); }
    parapets(C, R, .7); const L0 = ax === 'x' ? R.x0 : R.y0, L1 = ax === 'x' ? R.x1 : R.y1;
    for (let p = L0 + 1.5; p < L1 - 1; p += rf(r, 2.5, 4)) { const [x, y] = ax === 'x' ? [p, R.y0 + .9] : [R.x0 + .9, p]; if (nearOpen(R, x, y, 1.5)) continue; const k = r(); if (k < .3) lamp(C, R, x, y, z, R.lampsLit); else if (k < .7) C.spr({ k: pick(r, AREA_PROPS[C.area] || ['crate']), x, y, z }); else C.spr({ k: 'pot', x, y, z }); }
    if (C.det >= 1) { const [x0, y0] = ax === 'x' ? [L0 + 2, R.y0 + .3] : [R.x0 + .3, L0 + 2], [x1, y1] = ax === 'x' ? [L1 - 2, R.y1 - .3] : [R.x1 - .3, L1 - 2]; C.wires.push({ pts: [[x0, y0, z + 4.2], [x1, y1, z + 3.6]], sag: .3, c: 'tw1' }); }
    R.feature = 'shopfronts close on one side'; },
  club(C, R) { const r = C.r, z = R.z; indoorShell(C, R, { floor: 'boards', wall: 'wainscot', h: 3.8 });
    const st = cornerSpot(R, 4.2, 3.2); if (st) { solid(C, R, Object.assign({}, st, { z0: z - .1, z1: z + .4, top: 'boards', sx: 'boards', sy: 'boards' })); C.box({ x0: st.x0 + .3, y0: st.y0 + .2, x1: st.x0 + 1.9, y1: st.y0 + .8, z0: z + .4, z1: z + 1.6, top: 'lacquer', sx: 'lacquer', sy: 'pianoFront' }); C.spr({ k: 'stand', x: st.x0 + 2.8, y: st.y0 + 1.8, z: z + .4 }); C.spr({ k: 'amp', x: st.x1 - .6, y: st.y0 + .6, z: z + .4 }); }
    const bar = backRun(R, 'y0', 5, .8); if (bar) { solid(C, R, Object.assign(bar, { z0: z, z1: z + 1, top: 'boards', sx: 'boards', sy: 'brass' })); }
    for (let k = 0; k < 5; k++) { const x = rf(r, R.x0 + 3, R.x1 - 3), y = rf(r, R.y0 + 3, R.y1 - 3); if (free(R, x, y, 1) && !nearOpen(R, x, y, 2)) { C.spr({ k: 'table', x, y, z }); C.spr({ k: 'chair', x: x + .5, y: y + .4, z }); R.obs.push([x - .3, y - .3, x + .3, y + .3]); } }
    R.feature = 'stage, bar, tables'; },
  shop(C, R) { const r = C.r, z = R.z; indoorShell(C, R, { floor: 'boards', wall: 'shelvesWall', h: 3.6 });
    for (const e of ['x0', 'y0']) { const run = backRun(R, e, 4, .8); if (run) solid(C, R, Object.assign(run, { z0: z, z1: z + 1, top: 'boards', sx: 'boards', sy: 'boards' })); }
    const cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2; if (!nearOpen(R, cx, cy, 3)) solid(C, R, { x0: cx - 1.4, y0: cy - .5, x1: cx + 1.4, y1: cy + .5, z0: z, z1: z + 1.4, top: 'boards', sx: 'shelvesWall', sy: 'shelvesWall' });
    for (let k = 0; k < 3; k++) { const x = rf(r, R.x0 + 1, R.x1 - 1), y = R.y1 - 1.2; if (free(R, x, y, .6)) C.spr({ k: pick(r, ['crate', 'crate', 'barrel', 'pot']), x, y, z }); } R.feature = 'shelves, a counter, crates'; },
  hall(C, R) { const r = C.r, z = R.z; indoorShell(C, R, { floor: 'boards', wall: 'winIn', h: 5 }); for (const e of ['x0', 'y0']) { const run = backRun(R, e, 6, .6); if (run) for (let q = 0; q < 6; q++) C.spr({ k: 'chair', x: e === 'x0' ? run.x0 + .3 : run.x0 + q + .5, y: e === 'x0' ? run.y0 + q + .5 : run.y0 + .3, z }); }
    const st = cornerSpot(R, 2.2, 1.2); if (st) C.box(Object.assign({}, st, { z0: z, z1: z + 1.3, top: 'lacquer', sx: 'lacquer', sy: 'pianoFront' })); R.feature = 'chairs and stands round a podium, a piano'; },
  concourse(C, R) { const r = C.r, z = R.z, A = C.A; indoorShell(C, R, { floor: 'marbleTile', wall: 'winIn', h: 6 });
    for (const e of ['x0', 'y0']) for (const [a, b] of freeSegs(R, e, 1)) for (let p = a + 2; p < b - 1; p += 5) { const [x, y] = edgeAt(R, e, p, .9); solid(C, R, { x0: x - .35, y0: y - .35, x1: x + .35, y1: y + .35, z0: z, z1: z + 6, top: A.trim, sx: 'column', sy: 'column' }); }
    const bd = backRun(R, 'x0', 4, .3); if (bd) C.box(Object.assign(bd, { z0: z + 2.6, z1: z + 4, sx: 'board', sy: 'board', top: 'stoneTop', noShadow: true }));
    for (let k = 0; k < 4; k++) { const x = rf(r, R.x0 + 3, R.x1 - 3), y = R.y1 - 2; if (free(R, x, y, 1)) C.spr({ k: 'bench', x, y, z }); } R.feature = 'departure board, pillars along the walls'; },
  glasshouse(C, R) { const r = C.r, z = R.z, A = C.A; indoorShell(C, R, { floor: 'gravel', wall: 'glass', h: 4.4, roof: false });
    for (const e of ['x0', 'y0']) { const run = backRun(R, e, 6, 1.6); if (run) { solid(C, R, Object.assign({}, run, { z0: z, z1: z + .45, top: 'flowerbed', sx: 'hedge', sy: 'hedge' })); C.spr({ k: 'tree', x: (run.x0 + run.x1) / 2, y: (run.y0 + run.y1) / 2, z: z + .45, w: 50, h: 60, style: 'leaf', seed: ri(r, 1, 999) }); } }
    const st = cornerSpot(R, 2.2, 1.2); if (st) C.box(Object.assign({}, st, { z0: z, z1: z + 1.3, top: 'lacquer', sx: 'lacquer', sy: 'pianoFront' })); R.feature = 'planting beds, a piano among the palms'; },
  arcade(C, R) { const r = C.r, z = R.z, A = C.A, ax = R.axis; indoorShell(C, R, { floor: 'marbleTile', wall: 'shopIn', h: 4.2 });
    const L0 = ax === 'x' ? R.x0 : R.y0, L1 = ax === 'x' ? R.x1 : R.y1, mid = ax === 'x' ? (R.y0 + R.y1) / 2 : (R.x0 + R.x1) / 2;
    for (let p = L0 + 3; p < L1 - 2; p += rf(r, 4, 5.5)) { const [x, y] = ax === 'x' ? [p, mid + .6] : [mid + .6, p]; if (nearOpen(R, x, y, 2)) continue; if (r() < .5) { C.spr({ k: 'bench', x, y, z }); R.obs.push([x - .7, y - .3, x + .7, y + .3]); } else { solid(C, R, { x0: x - .5, y0: y - .5, x1: x + .5, y1: y + .5, z0: z, z1: z + .5, top: 'soil', sx: 'stoneTop', sy: 'stoneTop' }); C.spr({ k: 'bush', x, y, z: z + .5, w: 12, h: 7, style: 'leaf', seed: ri(r, 1, 99) }); } }
    R.feature = 'shop windows, benches, planters'; },
  stairwell(C, R) { const r = C.r, A = C.A, ax = R.axis, z = R.z, L0 = ax === 'x' ? R.x1 : R.y1, span = ax === 'x' ? R.x1 - R.x0 : R.y1 - R.y0, land = 3, flRun = span - land * 2, steps = Math.max(5, Math.round(R.rise / .3)), run = flRun / steps;
    R.segs = [[L0 - land, L0, z], [L0 - land - flRun, L0 - land, null], [L0 - span, L0 - land - flRun, z + R.rise]];
    for (const [a, b, h] of [R.segs[0], R.segs[2]]) C.box(Object.assign(ax === 'x' ? { x0: a, x1: b, y0: R.y0, y1: R.y1 } : { y0: a, y1: b, x0: R.x0, x1: R.x1 }, { z0: BOT, z1: h, top: 'tileFloor', sx: A.retain, sy: A.retain, grime: false }));
    for (let k = 0; k < steps; k++) { const b = L0 - land - run * k, a = b - run; C.box(Object.assign(ax === 'x' ? { x0: a, x1: b, y0: R.y0, y1: R.y1 } : { y0: a, y1: b, x0: R.x0, x1: R.x1 }, { z0: BOT, z1: z + R.rise * (k + 1) / steps, top: 'stoneTop', sx: 'riser', sy: 'riser', grime: false })); }
    R.floor = (x, y) => { const q = ax === 'x' ? x : y; if (q >= R.segs[0][0]) return z; if (q <= R.segs[2][1]) return z + R.rise; return null; }; R.zTop = z + R.rise;
    const keep = R.floor; R.floor = null; indoorShell(C, R, { floor: null, wall: 'tileWall', h: 3.6 + R.rise, noTerrain: true }); R.floor = keep;
    R.feature = 'one flight and a landing'; },
  backrooms(C, R) { const r = C.r, z = R.z, A = C.A; indoorShell(C, R, { floor: 'boards', wall: 'brickIn', h: 3.4 });
    const ax = r() < .5 ? 'x' : 'y'; for (let k = 1; k < 3; k++) { const p = (ax === 'x' ? R.x0 : R.y0) + (ax === 'x' ? R.x1 - R.x0 : R.y1 - R.y0) * k / 3, len = (ax === 'x' ? R.y1 - R.y0 : R.x1 - R.x0) * rf(r, .45, .6), from = k % 2 ? (ax === 'x' ? R.y0 : R.x0) + .4 : (ax === 'x' ? R.y1 : R.x1) - .4 - len;
      const wall = ax === 'x' ? { x0: p - .15, x1: p + .15, y0: from, y1: from + len } : { y0: p - .15, y1: p + .15, x0: from, x1: from + len }; if (R.open.some(o => { const [px, py] = edgeAt(R, o.edge, (o.a0 + o.a1) / 2, .5); return px > wall.x0 - 2 && px < wall.x1 + 2 && py > wall.y0 - 2 && py < wall.y1 + 2; })) continue;
      solid(C, R, Object.assign(wall, { z0: z, z1: z + 2.3, top: A.trim, sx: 'brickIn', sy: 'brickIn' })); }
    for (let k = 0; k < 5; k++) { const x = rf(r, R.x0 + 1, R.x1 - 1), y = rf(r, R.y0 + 1, R.y1 - 1); if (free(R, x, y, .8) && !nearOpen(R, x, y, 2)) { C.spr({ k: pick(r, ['crate', 'barrel', 'crate']), x, y, z }); R.obs.push([x - .4, y - .4, x + .4, y + .4]); } }
    const sh = backRun(R, 'x0', 4, .6); if (sh) solid(C, R, Object.assign(sh, { z0: z, z1: z + 2, top: 'boards', sx: 'shelvesWall', sy: 'shelvesWall' }));
    R.feature = 'partitions, shelves, crates'; },
  reward(C, R) { terrain(C, R, C.A.trim); parapets(C, R); const r = C.r, cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2; decal(C, R, cx, cy, 3.2, 3.2, 'mosaic'); C.spr({ k: 'pedestal', x: cx, y: cy, z: R.z }); C.light(cx, cy, R.z + 1.3, JADE, 1.1, 1.8); R.obs.push([cx - .5, cy - .5, cx + .5, cy + .5]);
    for (const [x, y] of [[R.x0 + 1.3, R.y0 + 1.3], [R.x1 - 1.3, R.y0 + 1.3]]) { if (nearOpen(R, x, y, 1.8)) continue; solid(C, R, { x0: x - .8, y0: y - .8, x1: x + .8, y1: y + .8, z0: R.z, z1: R.z + .5, top: 'soil', sx: C.A.trim, sy: C.A.trim }); C.spr({ k: 'tree', x, y, z: R.z + .5, w: 40, h: 50, style: C.A.tree, seed: ri(r, 1, 999) }); }
    C.spr({ k: 'bench', x: cx + 2, y: R.y1 - 1.2, z: R.z }); lamp(C, R, R.x1 - .8, R.y1 - .8, R.z, true); R.feature = 'plinth, bench, two trees'; },
  miniboss(C, R) { terrain(C, R); parapets(C, R); kit(C, R, C.area === 'gardens' ? 'rehearsal' : 'tram'); kit(C, R, 'cafe'); frontLamps(C, R); backDress(C, R, { trees: .7 }); floorDress(C, R); wornPath(C, R); const r = C.r, cx = (R.x0 + R.x1) / 2, cy = (R.y0 + R.y1) / 2;
    for (let k = 0; k < 8; k++) { const a = k / 8 * Math.PI * 2 + .39, x = cx + Math.cos(a) * 7.2, y = cy + Math.sin(a) * 7.2; if (nearOpen(R, x, y, 3)) continue; solid(C, R, { x0: x - .8, y0: y - .8, x1: x + .8, y1: y + .8, z0: R.z, z1: R.z + .5, top: 'soil', sx: C.A.trim, sy: C.A.trim }); C.spr({ k: 'bush', x, y, z: R.z + .5, w: 14, h: 6, style: C.A.bush, seed: k }); }
    decal(C, R, cx, cy, 5, 5, 'stoneTop'); },
  amphi(C, R) { const A = C.A, z = R.z, r = C.r; C.box({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1, z0: BOT, z1: z, top: 'marbleTile', sx: A.retain, sy: A.retain, grime: false });
    // tiers rise toward the back corner in quarter rings; the stage sits at the front, the floor between is the arena
    const cx = R.x0 + 1, cy = R.y0 + 1; for (let t = 0; t < 5; t++) { const r0 = 11 + t * 1.6, h = (t + 1) * .55; for (let k = 0; k < 12; k++) { const a0 = k / 12 * Math.PI / 2, a1 = (k + 1) / 12 * Math.PI / 2, am = (a0 + a1) / 2, x = cx + Math.cos(am) * r0, y = cy + Math.sin(am) * r0, s = .85 + t * .12;
      if (x > R.x1 - 1 || y > R.y1 - 1) continue; C.box({ x0: x - s, y0: y - s, x1: x + s, y1: y + s, z0: z, z1: z + h, top: 'stoneTop', sx: 'riser', sy: 'riser', grime: false }); } }
    for (let t = 0; t < 3; t++) { const rr = 4 + t * 2; for (let k = 0; k < 8; k++) { const a = (k + .5) / 8 * Math.PI / 2; decal(C, R, cx + Math.cos(a) * rr, cy + Math.sin(a) * rr, .5, .5, 'stoneTop'); } }
    parapets(C, R, .5); R.feature = 'tiers + stage'; },
};
// extra tiles used above that the kit lacks get mapped to existing ones
const TILE_ALIAS = { glassWall: 'plasterWarm' };

// ---------- spawns ----------
const COST = { e3: 3, e2: 2, e4: 2, e1: 4, mb1: 9 };
function spawns(C, R) {
  const T = TYPES[R.type]; if (T.combat === false) return; const r = C.r, area = (R.x1 - R.x0) * (R.y1 - R.y0);
  let budget = Math.round((T.cls === 'O' ? 9 : T.cls === 'M' ? 7 : 5) * Math.min(1.4, Math.max(.7, area / 260)) * (R.scale || 1));
  const want = [];
  if (R.type === 'miniboss' || R.type === 'amphi') { want.push('mb1'); budget -= 9; }
  if (T.cls === 'O' && budget >= 4 && r() < .75) { want.push('e1'); budget -= 4; }
  if ((R.type === 'stairhall' || R.type === 'ledge') && budget >= 2) { want.push('e4'); budget -= 2; if (budget >= 3) { want.push('e3'); budget -= 3; } }
  while (budget >= 2) { const k = budget >= 3 && r() < .5 ? 'e3' : r() < .55 ? 'e2' : 'e4'; want.push(k); budget -= COST[k]; }
  const entry = R.entryPt || [(R.x0 + R.x1) / 2, R.y1];
  for (const k of want) {
    const pack = k === 'e3' ? 3 : 1; let tries = 0, ok = false, x = 0, y = 0;
    while (tries++ < 60 && !ok) {
      if (k === 'e4' && R.segs) { const top = R.segs.filter(s => s[2] != null).sort((p, q) => q[2] - p[2])[0]; const u = rf(r, top[0] + .8, top[1] - .8); [x, y] = R.axis === 'x' ? [u, rf(r, R.y0 + 1.5, R.y1 - 1.5)] : [rf(r, R.x0 + 1.5, R.x1 - 1.5), u]; }
      else if (k === 'e4') { const e = pick(r, ['x0', 'y0']); const [a, b] = edgeRange(R, e); [x, y] = edgeAt(R, e, rf(r, a + 1.5, b - 1.5), rf(r, 1.6, 2.6)); }
      else { x = rf(r, R.x0 + 1.8, R.x1 - 1.8); y = rf(r, R.y0 + 1.8, R.y1 - 1.8); }
      const fz = zAt(R, x, y); if (fz == null) continue;
      ok = free(R, x, y, k === 'e1' || k === 'mb1' ? 1.4 : .7) && Math.hypot(x - entry[0], y - entry[1]) > Math.min(7, (R.x1 - R.x0 + R.y1 - R.y0) / 4) && !C.spawns.some(s => s.room === R.i && Math.hypot(s.x - x, s.y - y) < 2.2);
    }
    if (!ok) continue;
    for (let p = 0; p < pack; p++) { const a = p / pack * Math.PI * 2, px = x + (pack > 1 ? Math.cos(a) * .7 : 0), py = y + (pack > 1 ? Math.sin(a) * .7 : 0), fz = zAt(R, px, py); C.spawns.push({ key: k, x: px, y: py, z: fz == null ? zAt(R, x, y) : fz, room: R.i, face: entry }); }
  }
}

// ---------- flows: which rooms, in what order and graph shape ----------
const FLOWS = {
  breathing: { name: 'Breathing climb', blurb: 'One path. Tight climbs and open terraces alternate on an irregular breath; specials break the rhythm.' },
  fork: { name: 'Fork and rejoin', blurb: 'At a few landings the path splits: a tight route or an open one, each showing its reward. They meet again above.' },
  spine: { name: 'Terrace spine', blurb: 'A long stair spine climbs the hill. Terraces open off its landings; clearing one releases the next flight. Some are optional.' },
  crescendo: { name: 'Crescendo', blurb: 'Rooms and fights grow as you climb, connectors tighten, and it ends on the band’s big plaza fight.' },
};
function enabledTypes(opts, area, cls) { return Object.keys(TYPES).filter(k => { const T = TYPES[k]; if (opts.disabled && opts.disabled[k]) return false; if (T.areas && !T.areas.includes(area)) return false; if (cls && T.cls !== cls) return false; if (T.end) return false; return true; }); }
function chooseType(r, opts, area, cls, prev) {
  const indoor = (opts.indoorAs || 'side') !== 'side' && r() < (opts.indoor == null ? .18 : opts.indoor);
  if (!indoor) { /* close-quarters rooms only come in runs or as side rooms */ }
  let list = enabledTypes(opts, area, cls).filter(k => !TYPES[k].special && !!TYPES[k].indoor === indoor && !TYPES[k].close);
  if (!list.length) list = enabledTypes(opts, area, cls).filter(k => !TYPES[k].special && !TYPES[k].indoor && !TYPES[k].close);
  if (!list.length) list = enabledTypes(opts, area, null).filter(k => !TYPES[k].special && !TYPES[k].close);
  if (!list.length) list = ['plaza'];
  return wpick(r, list, k => (k === prev ? .2 : 1) * (k === 'stairhall' ? (opts.stairFights == null ? .5 : opts.stairFights) * 3 : TYPES[k].w || 1));
}
function specialPick(r, opts, area, used) { const list = ['safe', 'reward', 'melody', 'buskers', 'bandshell', 'overlook'].filter(k => !(opts.disabled && opts.disabled[k]) && (!TYPES[k].areas || TYPES[k].areas.includes(area)) && !(used[k] >= (k === 'safe' ? 1 : 1))); return list.length ? pick(r, list) : null; }
function planChain(r, opts, area, n, flow) {
  const seq = []; let cls = 'M', run = 0, since = 0; const used = {};
  for (let i = 0; i < n; i++) {
    if (flow === 'crescendo') cls = ['T', 'M', 'T', 'M', 'T', 'O', 'T', 'M', 'T', 'O'][i % 10];
    else { const tr = cls === 'O' ? { T: .55, M: .4, O: .05 } : cls === 'M' ? { T: .4, M: .2, O: .4 } : { T: run >= 2 ? 0 : .35, M: .25, O: run >= 2 ? .75 : .4 }; const x = r(); cls = x < tr.T ? 'T' : x < tr.T + tr.M ? 'M' : 'O'; }
    run = cls === 'T' ? run + 1 : 0;
    const type = chooseType(r, opts, area, cls, seq.length ? seq[seq.length - 1].type : null);
    seq.push({ type, scale: flow === 'crescendo' ? .75 + .6 * i / Math.max(1, n - 1) : 1 }); since++;
    if (since >= 3 && r() < (opts.specials == null ? .45 : opts.specials) && i < n - 1) { const sp = specialPick(r, opts, area, used); if (sp) { used[sp] = (used[sp] || 0) + 1; seq.push({ type: sp, scale: 1 }); since = 0; if (TYPES[sp].combat === false) cls = 'O'; } }
  }
  // every so often the path goes indoors for a few rooms
  const runP = opts.indoorRuns == null ? .6 : opts.indoorRuns, closeT = Object.keys(TYPES).filter(k => TYPES[k].indoor && TYPES[k].close && !(opts.disabled && opts.disabled[k]));
  if (closeT.length && seq.length > 3 && r() < runP) { const at = 2 + Math.floor(r() * Math.max(1, seq.length - 3)), n2 = r() < .5 ? 2 : 3, run = []; for (let k = 0; k < n2; k++) run.push({ type: k === n2 - 1 && closeT.includes('stairwell') && r() < .6 ? 'stairwell' : pick(r, closeT.filter(t => t !== 'stairwell')) || closeT[0], scale: 1, door: true });
    if (run[0].type === 'stairwell') run[0].type = closeT.find(t => t !== 'stairwell') || 'arcade'; seq.splice(at, 0, ...run); }
  const endT = area === 'concert' && !(opts.disabled && opts.disabled.amphi) ? 'amphi' : !(opts.disabled && opts.disabled.miniboss) ? 'miniboss' : null; if (endT && opts.ending !== false) seq.push({ type: endT, scale: 1 });
  return seq;
}

// ---------- layout ----------
let SIZE = 1.3;
function sizeOf(r, type, scale) { const T = TYPES[type], k = Math.sqrt(scale || 1) * (T.cls === 'T' || T.indoor || T.hidden ? 1 : SIZE); return { L: rf(r, T.L[0], T.L[1]) * k, W: rf(r, T.W[0], T.W[1]) * k }; }
function overlaps(a, b, m) { return a.x0 < b.x1 + m && a.x1 > b.x0 - m && a.y0 < b.y1 + m && a.y1 > b.y0 - m; }
function kindFor(dz) { /* 'door' is only ever asked for explicitly */ return dz < -.45 ? 'down' : dz < .45 ? 'level' : dz < 2 ? 'ramp' : dz > 5 ? 'landing' : 'stairs'; }
function gapFor(dz, kind) { kind = kind || kindFor(dz); return kind === 'door' ? 1.2 : kind === 'level' ? 4 : kind === 'down' ? Math.ceil(-dz / STEP_RISE) * STEP_RUN + 1 : kind === 'ramp' ? Math.ceil(dz / .15) * STEP_RUN : Math.max(1, Math.ceil(dz / STEP_RISE)) * STEP_RUN + (kind === 'landing' ? 2 : 0); }
// how far each connector climbs: 'steady' climbs at every room, 'terraced' keeps districts level and climbs in
// bursts, 'rolling' wanders up and down while still ending higher than it began
function dzFor(r, opts, type) { if (type === 'bridge') return rf(r, -.3, .3); const q = r(), style = opts.climb || 'terraced';
  if (style === 'steady') return q < .1 ? rf(r, 5.4, 7.2) : q < .24 ? rf(r, .9, 1.7) : q < .3 ? rf(r, 0, .3) : rf(r, 2.4, 4.4);
  if (style === 'rolling') return q < .3 ? rf(r, -.2, .2) : q < .58 ? rf(r, -2, -.6) : rf(r, .8, 2.6);
  return q < .48 ? rf(r, -.2, .2) : q < .62 ? rf(r, -1.4, -.6) : q < .84 ? rf(r, 3, 4.5) : rf(r, 5.2, 7); }
// place room B behind room A through A's back edge on `axis` with a stair of `dz`; returns the connector or null
function attach(r, A, B, axis, dz, foot, opts) {
  const kind = (opts && opts.kind) || kindFor(dz), g = kind === 'alley' ? Math.max(Math.ceil(Math.abs(dz) / STEP_RISE) * STEP_RUN + 3, (opts && opts.alleyLen) || 7) : gapFor(dz, kind), open = kind === 'door' ? 1.8 : kind === 'alley' ? Math.min(rf(r, 2.4, 3.2), B.W - 1.6) : Math.min(rf(r, 3.2, 4.4), B.W - 1.6);
  const aEdge = axis === 'x' ? 'x0' : 'y0', [a0, a1] = edgeRange(A, aEdge);
  // where the stair leaves A: inside the free part of A's edge, and inside A's top segment for climbing rooms
  let lo = a0 + 1, hi = a1 - 1 - open; if (A.segs && A.axis !== axis) { const top = A.segs.filter(s => s[2] != null).sort((p, q) => q[2] - p[2])[0]; lo = Math.max(lo, top[0] + .5); hi = Math.min(hi, top[1] - .5 - open); }
  if (hi < lo) return null;
  for (let tries = 0; tries < 14; tries++) {
    const s = rf(r, lo, hi), mid = s + open / 2, L = B.L, W = B.W; const offMin = Math.min(1.5, Math.max(.5, (W - open) / 2 - .01)); let offMax = W - offMin - open; if (opts && opts.crossMin != null) offMax = Math.min(offMax, s - opts.crossMin); if (offMax < offMin) continue; const off = rf(r, offMin, offMax);
    let b;
    if (axis === 'x') { const x1 = A.x0 - g; b = { x0: x1 - L, x1, y0: s - off, y1: s - off + W }; }
    else { const y1 = A.y0 - g; b = { y0: y1 - L, y1, x0: s - off, x1: s - off + W }; }
    const stair = axis === 'x' ? { x0: A.x0 - g, x1: A.x0, y0: s, y1: s + open } : { y0: A.y0 - g, y1: A.y0, x0: s, x1: s + open };
    if (A.open.some(o => o.edge === aEdge && o.a0 < s + open + 1.2 && o.a1 > s - 1.2)) continue;
    if (foot.some(f => f !== A && (overlaps(f, b, 1.2) || overlaps(f, stair, .4)))) continue;
    Object.assign(B, b); B.entryEdge = axis === 'x' ? 'x1' : 'y1';
    const zFrom = zExitOf(A);
    B.open.push({ edge: B.entryEdge, a0: s, a1: s + open }); A.open.push({ edge: aEdge, a0: s, a1: s + open });
    B.entryPt = axis === 'x' ? [B.x1 - 1, mid] : [mid, B.y1 - 1];
    return { axis, from: A.i, to: B.i, s, open, g, zFrom: zFrom == null ? A.z : zFrom, zTo: B.z, kind, stair };
  }
  return null;
}
function alleyZ(c, u) { const n = Math.max(0, Math.round(Math.abs(c.zTo - c.zFrom) / STEP_RISE)), run = n * STEP_RUN, fa = (c.g - run) / 2; if (u <= fa) return c.zFrom; if (u >= fa + run) return c.zTo; return c.zFrom + (c.zTo - c.zFrom) * (u - fa) / Math.max(.01, run); }
// The alley floor (flat, a flight in the middle, flat), buildings either side across the gap, and the building on the
// camera side in two versions: closed (full height) and open (cut to a low wall) for when the player is in the alley.
function buildAlley(C, c, rooms) { const A = C.A, Ar = rooms[c.from], B = rooms[c.to], r = C.r, id = 1000 + c.k, dz = c.zTo - c.zFrom, n = Math.max(0, Math.round(Math.abs(dz) / STEP_RISE)), run = n * STEP_RUN, fa = (c.g - run) / 2;
  const strip = (u0, u1, v0, v1) => c.axis === 'x' ? { x0: Ar.x0 - u1, x1: Ar.x0 - u0, y0: v0, y1: v1 } : { y0: Ar.y0 - u1, y1: Ar.y0 - u0, x0: v0, x1: v1 };
  C.box(Object.assign(strip(0, fa, c.s, c.s + c.open), { z0: BOT, z1: c.zFrom, top: 'paving', sx: A.retain, sy: A.retain, grime: false }));
  for (let k = 0; k < n; k++) C.box(Object.assign(strip(fa + k * STEP_RUN, fa + (k + 1) * STEP_RUN, c.s, c.s + c.open), { z0: BOT, z1: c.zFrom + dz * (k + 1) / n, top: A.trim, sx: 'riser', sy: 'riser', grime: false }));
  C.box(Object.assign(strip(fa + run, c.g, c.s, c.s + c.open), { z0: BOT, z1: c.zTo, top: 'paving', sx: A.retain, sy: A.retain, grime: false }));
  const lo = c.axis === 'x' ? Math.max(Ar.y0, B.y0) : Math.max(Ar.x0, B.x0), hi = c.axis === 'x' ? Math.min(Ar.y1, B.y1) : Math.min(Ar.x1, B.x1), zb = Math.min(c.zFrom, c.zTo), ztop = Math.max(c.zFrom, c.zTo);
  // how tall a block may stand here without hiding a room behind it
  const capAt = q => { let top = 99; const u0 = q.x0 - q.y1, u1 = q.x1 - q.y0, depth = q.x0 + q.y0; for (const Q of rooms) { if (Q === Ar) continue; const fu0 = Q.x0 - Q.y1, fu1 = Q.x1 - Q.y0; if (fu1 < u0 || fu0 > u1 || Q.x0 + Q.y0 > q.x1 + q.y1) continue; top = Math.min(top, Q.z + Math.max(0, depth - (Q.x1 + Q.y1)) * .53 + 2.2); } return top; };
  const fac = pick(r, A.facades), back = strip(0, c.g, lo, c.s), front = strip(0, c.g, c.s + c.open, hi);
  if (c.s - lo > .4) C.box(Object.assign(back, { z0: BOT, z1: Math.max(ztop + 2.4, Math.min(ztop + rf(r, 4, 7), capAt(back))), top: pick(r, A.roofs), sx: fac, sy: fac, wins: .45, lit: A.lit, vines: .5, shops: true, seed: c.k * 31 + 7 }));
  if (hi - c.s - c.open > .4) { const h = ztop + rf(r, 4, 6.5);
    C.box(Object.assign({}, front, { z0: BOT, z1: h, top: pick(r, A.roofs), sx: fac, sy: fac, wins: .45, lit: A.lit, vines: .5, shops: true, seed: c.k * 31 + 9, vis: 'c' + id }));
    C.box(Object.assign({}, front, { z0: BOT, z1: zb + .9, top: A.trim, sx: fac, sy: fac, grime: false, seed: c.k * 31 + 9, vis: 'o' + id })); }
  // life in the alley: a lamp at the mouth, washing across it, pots by the doors
  const [lx, ly] = c.axis === 'x' ? [Ar.x0 - .6, c.s + .4] : [c.s + .4, Ar.y0 - .6]; C.spr({ k: 'lamp', x: lx, y: ly, z: c.zFrom, h: 58, lit: Ar.lampsLit }); if (Ar.lampsLit) C.light(lx, ly, c.zFrom + 3, SODIUM, 1.4, 2.6);
  if (C.det >= 1 && r() < .7) { const u = rf(r, 1.5, c.g - 1.5), w = c.axis === 'x' ? { pts: [[Ar.x0 - u, c.s, alleyZ(c, u) + 3.2], [Ar.x0 - u, c.s + c.open, alleyZ(c, u) + 3.2]], sag: .25, c: 'tw1' } : { pts: [[c.s, Ar.y0 - u, alleyZ(c, u) + 3.2], [c.s + c.open, Ar.y0 - u, alleyZ(c, u) + 3.2]], sag: .25, c: 'tw1' }; C.wires.push(w); for (let q = 1; q < 4; q++) { const t = q / 4, [x, y, z] = [w.pts[0][0] + (w.pts[1][0] - w.pts[0][0]) * t, w.pts[0][1] + (w.pts[1][1] - w.pts[0][1]) * t, w.pts[0][2] - .25 * 4 * t * (1 - t)]; C.spr({ k: 'cloth' + (1 + (q + c.k) % 4), x, y, z, hang: true, dz: .1 }); } }
  if (C.det >= 1) for (let q = 0; q < 2; q++) { const u = rf(r, .8, c.g - .8), [x, y] = c.axis === 'x' ? [Ar.x0 - u, c.s + .35] : [c.s + .35, Ar.y0 - u]; C.spr({ k: pick(r, ['pot', 'crate', 'bike']), x, y, z: alleyZ(c, u) }); }
}
function buildConn(C, c, rooms) { const A = C.A, Ar = rooms[c.from], dzc = c.zTo - c.zFrom, flat = c.kind === 'landing' ? 2 : c.kind === 'down' ? 1 : 0, n = Math.max(1, Math.round(Math.abs(dzc) / (c.kind === 'ramp' ? .15 : STEP_RISE))), run = (c.g - flat) / n, rise = dzc / n, zCourt = Math.min(c.zFrom, c.zTo);
  if (c.kind === 'alley') return buildAlley(C, c, rooms);
  // forecourt at the lower room's level across the gap, then the flight
  if (c.axis === 'x') { const y0 = Math.max(Ar.y0, rooms[c.to].y0), y1 = Math.min(Ar.y1, rooms[c.to].y1); if (y1 > y0) C.box({ x0: Ar.x0 - c.g, x1: Ar.x0, y0, y1, z0: BOT, z1: zCourt, top: A.floor, sx: A.retain, sy: A.retain, grime: false }); }
  else { const x0 = Math.max(Ar.x0, rooms[c.to].x0), x1 = Math.min(Ar.x1, rooms[c.to].x1); if (x1 > x0) C.box({ y0: Ar.y0 - c.g, y1: Ar.y0, x0, x1, z0: BOT, z1: zCourt, top: A.floor, sx: A.retain, sy: A.retain, grime: false }); }
  if (c.kind === 'door') { const B = rooms[c.to], th = c.axis === 'x' ? { x0: Ar.x0 - c.g, x1: Ar.x0, y0: c.s, y1: c.s + c.open } : { y0: Ar.y0 - c.g, y1: Ar.y0, x0: c.s, x1: c.s + c.open };
    C.box(Object.assign({}, th, { z0: c.zFrom - 1, z1: c.zFrom + .05, top: 'boards', sx: A.trim, sy: A.trim, grime: false }));
    for (const q of [c.s - .25, c.s + c.open]) C.box(c.axis === 'x' ? { x0: Ar.x0 - c.g, x1: Ar.x0 - c.g + .3, y0: q, y1: q + .25, z0: c.zFrom, z1: c.zFrom + 2.6, top: A.trim, sx: 'boards', sy: 'boards', grime: false } : { y0: Ar.y0 - c.g, y1: Ar.y0 - c.g + .3, x0: q, x1: q + .25, z0: c.zFrom, z1: c.zFrom + 2.6, top: A.trim, sx: 'boards', sy: 'boards', grime: false });
    C.box(c.axis === 'x' ? { x0: Ar.x0 - c.g, x1: Ar.x0 - c.g + .3, y0: c.s - .25, y1: c.s + c.open + .25, z0: c.zFrom + 2.4, z1: c.zFrom + 2.75, top: A.trim, sx: 'boards', sy: 'boards', grime: false } : { y0: Ar.y0 - c.g, y1: Ar.y0 - c.g + .3, x0: c.s - .25, x1: c.s + c.open + .25, z0: c.zFrom + 2.4, z1: c.zFrom + 2.75, top: A.trim, sx: 'boards', sy: 'boards', grime: false });
    C.light(c.axis === 'x' ? Ar.x0 - .2 : c.s + c.open / 2, c.axis === 'x' ? c.s + c.open / 2 : Ar.y0 - .2, c.zFrom + 2.3, WARM, 1.4, 2.2); return; }
  // the walk lies 12 mm above the forecourt (and its lit edge), so the game's GPU can tell them apart
  if (c.kind === 'level') { if (c.axis === 'x') C.box({ x0: Ar.x0 - c.g, x1: Ar.x0, y0: c.s, y1: c.s + c.open, z0: c.zFrom - 1, z1: Math.max(c.zTo, zCourt + .012), top: 'boards', sx: A.retain, sy: A.retain, grime: false }); else C.box({ y0: Ar.y0 - c.g, y1: Ar.y0, x0: c.s, x1: c.s + c.open, z0: c.zFrom - 1, z1: Math.max(c.zTo, zCourt + .012), top: 'boards', sx: A.retain, sy: A.retain, grime: false }); }
  else for (let k = 0, off = 0; k < n; k++) { if (flat && k === (c.kind === 'down' ? 0 : Math.floor(n / 2))) { const top0 = c.zFrom + rise * k; if (c.axis === 'x') C.box({ x0: Ar.x0 - off - flat, x1: Ar.x0 - off, y0: c.s, y1: c.s + c.open, z0: BOT, z1: top0, top: A.trim, sx: 'riser', sy: A.retain, grime: false }); else C.box({ y0: Ar.y0 - off - flat, y1: Ar.y0 - off, x0: c.s, x1: c.s + c.open, z0: BOT, z1: top0, top: A.trim, sy: 'riser', sx: A.retain, grime: false }); off += flat; }
    const top = c.zFrom + rise * (k + 1); if (c.axis === 'x') { const xb = Ar.x0 - off - run * 0, xa = xb - run; C.box({ x0: xa, x1: xb, y0: c.s, y1: c.s + c.open, z0: BOT, z1: top, top: A.trim, sx: 'riser', sy: A.retain, grime: false }); }
    else { const yb = Ar.y0 - off, ya = yb - run; C.box({ y0: ya, y1: yb, x0: c.s, x1: c.s + c.open, z0: BOT, z1: top, top: A.trim, sy: 'riser', sx: A.retain, grime: false }); } off += run; }
  // the retaining wall beside the flight: pipes, a niche, a bronze plaque with a stave
  { const B = rooms[c.to], kinds = ['pipeWall', 'niche', 'plaque', 'pipeWall'], wallZ0 = c.zFrom, wallZ1 = Math.min(c.zTo, c.zFrom + 2.6); if (wallZ1 - wallZ0 > 1.2) for (let k = 0; k < 2; k++) {
    const lo = c.axis === 'x' ? Math.max(Ar.y0, B.y0) : Math.max(Ar.x0, B.x0), hi = c.axis === 'x' ? Math.min(Ar.y1, B.y1) : Math.min(Ar.x1, B.x1); const p = lo + (hi - lo) * (k ? .78 : .2); if (Math.abs(p - (c.s + c.open / 2)) < c.open / 2 + 1.4) continue;
    const kind = kinds[(c.from + k) % kinds.length], w = kind === 'pipeWall' ? .5 : 1.2;
    if (c.axis === 'x') C.box({ x0: B.x1, x1: B.x1 + .05, y0: p - w / 2, y1: p + w / 2, z0: wallZ0, z1: wallZ1, sx: kind, sy: kind, grime: false, noShadow: true });
    else C.box({ y0: B.y1, y1: B.y1 + .05, x0: p - w / 2, x1: p + w / 2, z0: wallZ0, z1: wallZ1, sy: kind, sx: kind, grime: false, noShadow: true }); } }
  // a low cheek wall on the camera side of the flight
  if (c.axis === 'x') C.box({ x0: Ar.x0 - c.g, x1: Ar.x0, y0: c.s + c.open, y1: c.s + c.open + .25, z0: BOT, z1: c.zFrom + .6, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
  else C.box({ y0: Ar.y0 - c.g, y1: Ar.y0, x0: c.s + c.open, x1: c.s + c.open + .25, z0: BOT, z1: c.zFrom + .6, top: A.trim, sx: A.parapet, sy: A.parapet, grime: false });
}

function newRoom(i, type, z, scale, r) { const s = sizeOf(r, type, scale), T = TYPES[type]; const R = { i, type, z, L: s.L, W: s.W, scale, open: [], obs: [], low: [], lights: [], x0: 0, y0: 0, x1: 0, y1: 0, rise: T.rise || 0 }; if (T.rise) R.zTop = z + (type === 'ledge' ? T.rise * 2 / 3 : T.rise); return R; }
function setFoot(R, axis) { R.axis = axis; }
function zExitOf(R) { return R.zTop != null ? R.zTop : R.z; }

function generate(opts) {
  opts = Object.assign({ seed: 1, area: 'low', flow: 'breathing', rooms: 7, detail: 2, specials: .45, stairFights: .5, disabled: {} }, opts || {}); SIZE = opts.size == null ? 1.3 : opts.size;
  const r = rngOf(opts.seed * 7919 + 13), area = opts.area, A = AREAS[area], C = new Ctx(area, r, opts.detail);
  const rooms = [], conns = [], foot = [];
  const startAxis = r() < .5 ? 'x' : 'y';
  function make(type, z, scale, axis) { const R = newRoom(rooms.length, type, z, scale, r); R.axis = axis; R.lampsLit = AREAS[area].time !== 'morning'; R.lit = A.lit; rooms.push(R); return R; }
  function dims(R, axis) { if (axis === 'x') return { L: R.L, W: R.W }; return { L: R.L, W: R.W }; }
  function placeAfter(P, type, scale, prefer, lim) {
    // pick the exit axis: straight rooms keep their axis; others turn to stay centred on screen
    const T = TYPES[type]; let axes = lim && lim.only ? [lim.only] : P.axis && TYPES[P.type].straight ? [P.axis] : ['x', 'y'];
    const u = (P.x0 + P.x1) / 2 - (P.y0 + P.y1) / 2; if (axes.length === 2) axes = (prefer || (u > 6 ? 'x' : u < -6 ? 'y' : (r() < .5 ? 'x' : 'y'))) === 'x' ? ['x', 'y'] : ['y', 'x'];
    for (const ax of axes) for (let t = 0; t < 4; t++) {
      const dz = lim && lim.kind === 'door' ? 0 : dzFor(r, opts, type), z = zExitOf(P) + dz;
      const R = newRoom(rooms.length, type, z, scale, r); R.axis = ax; R.lampsLit = A.time !== 'morning'; R.lit = A.lit;
      const al = !lim && type !== 'bridge' && r() < (opts.alleys == null ? .35 : opts.alleys) ? { kind: 'alley', alleyLen: rf(r, 6, 10) } : null;
      const c = (al && attach(r, P, R, ax, dz, foot, al)) || attach(r, P, R, ax, dz, foot, lim); if (!c) continue;
      rooms.push(R); foot.push(R, c.stair); conns.push(c); return R;
    }
    return null;
  }
  // start room
  if (opts.single) { const first = make('landing', 0, 1, 'x'); first.x0 = 0; first.y0 = 0; first.x1 = 7; first.y1 = 7; first.open.push({ edge: 'x1', a0: 1.5, a1: 5.5 }); first.entryPt = [6, 3.5]; foot.push(first);
    const R = placeAfter(first, opts.single, 1, opts.singleAxis || (TYPES[opts.single].straight ? 'x' : 'x')); if (R && !TYPES[opts.single].end) placeAfter(R, 'landing', 1, R.axis === 'x' ? 'y' : 'x');
    C.plan = []; C.district = 0; planCity(C, rooms, conns, r);
    for (const Q of rooms) { Q.wallCap = e => capFor(Q, e, rooms); if (['plaza', 'court', 'terrace', 'market', 'grand'].includes(Q.type)) pickNotch(C, Q); if (Q.type === 'landing') { terrain(C, Q, A.trim); parapets(C, Q, .55); continue; } (BUILD[Q.type] || BUILD.plaza)(C, Q); }
    conns.forEach((c, k) => { c.k = k; buildConn(C, c, rooms); }); for (const Q of rooms) if (Q.type !== 'landing') spawns(C, Q); buildCity(C);
    for (const b of C.boxes) for (const k of ['top', 'sx', 'sy']) if (TILE_ALIAS[b[k]]) b[k] = TILE_ALIAS[b[k]];
    return { opts, area, A, rooms, conns, boxes: C.boxes, sprites: C.sprites, lights: C.lights, wires: C.wires, spawns: C.spawns, notes: [], focus: R ? R.i : 0, plan: C.plan }; }
  const plan = opts.flow === 'spine' ? null : planChain(r, opts, area, opts.rooms, opts.flow);
  let first;
  if (opts.flow === 'spine') first = make(pick(r, ['plaza', 'court', 'terrace']), 0, 1, startAxis);
  else first = make(plan[0].type, 0, plan[0].scale, startAxis);
  const s0 = sizeOf(r, first.type, first.scale); first.x0 = 0; first.y0 = 0; if (startAxis === 'x') { first.x1 = s0.L; first.y1 = s0.W; } else { first.y1 = s0.L; first.x1 = s0.W; }
  first.open.push({ edge: startAxis === 'x' ? 'x1' : 'y1', a0: (startAxis === 'x' ? first.y1 : first.x1) / 2 - 2, a1: (startAxis === 'x' ? first.y1 : first.x1) / 2 + 2 }); first.entryPt = startAxis === 'x' ? [first.x1 - 1, first.y1 / 2] : [first.x1 / 2, first.y1 - 1];
  foot.push(first);
  const notes = [];
  if (opts.flow === 'fork') {
    let P = first, i = 1; const want = opts.rooms;
    while (i < want) {
      if (i % 3 === 1 && i + 2 < want + 1) { // fork: tight branch on one side, open branch on the other, rejoin above
        let tight = chooseType(r, opts, area, 'T'), openT = chooseType(r, opts, area, r() < .5 ? 'O' : 'M');
        // a side path through a building: one branch of the fork goes indoors
        const inT = enabledTypes(opts, area, null).filter(k => TYPES[k].indoor && k !== 'concourse' && !TYPES[k].straight);
        if ((opts.indoorAs || 'side') !== 'path' && inT.length && r() < Math.min(.6, (opts.indoor == null ? .18 : opts.indoor) * 2.5)) tight = pick(r, inT);
        const tFlat = TYPES[tight].straight ? (opts.disabled.alley ? 'court' : 'alley') : tight; // a branch has to turn toward the rejoin, so climbing rooms become courts here
        const Bx = placeAfter(P, r() < .5 ? tFlat : openT, 1, 'x', { only: 'x', crossMin: P.y0 }); const By = Bx && placeAfter(P, Bx.type === tFlat ? openT : tFlat, 1, 'y', { only: 'y', crossMin: P.x0 });
        if (!Bx) { const R = placeAfter(P, chooseType(r, opts, area, null), 1); if (!R) break; P = R; i++; continue; }
        if (!By) { P = Bx; i++; notes.push('fork at room ' + Bx.i + ' had no room for a second branch'); continue; }
        Bx.branch = 'left'; By.branch = 'right';
        // rejoin: behind both
        const J = newRoom(rooms.length, chooseType(r, opts, area, 'O'), Math.max(zExitOf(Bx), zExitOf(By)) + ((opts.climb || 'terraced') === 'steady' ? rf(r, 2.6, 3.6) : rf(r, 0, 1.4)), 1, r); J.lampsLit = A.time !== 'morning'; J.lit = A.lit;
        const g1 = gapFor(J.z - zExitOf(Bx)), g2 = gapFor(J.z - zExitOf(By));
        J.x1 = By.x0 - g2; J.x0 = J.x1 - Math.max(J.L, 12); J.y1 = Bx.y0 - g1; J.y0 = J.y1 - Math.max(J.W, 12); J.axis = r() < .5 ? 'x' : 'y';
        const ox0 = Math.max(J.x0, Bx.x0) + 1, ox1 = Math.min(J.x1, Bx.x1) - 1, oy0 = Math.max(J.y0, By.y0) + 1, oy1 = Math.min(J.y1, By.y1) - 1;
        if (ox1 - ox0 < 3.4 || oy1 - oy0 < 3.4 || foot.some(f => f !== Bx && f !== By && overlaps(f, J, 1))) { P = By; i += 2; Bx.deadEnd = true; notes.push('the branches after room ' + P.i + ' could not meet; the left one became a side room'); continue; }
        rooms.push(J); foot.push(J);
        const w1 = Math.min(4, ox1 - ox0), w2 = Math.min(4, oy1 - oy0), s1 = rf(r, ox0, ox1 - w1), s2 = rf(r, oy0, oy1 - w2);
        Bx.open.push({ edge: 'y0', a0: s1, a1: s1 + w1 }); J.open.push({ edge: 'y1', a0: s1, a1: s1 + w1 }); conns.push({ axis: 'y', from: Bx.i, to: J.i, s: s1, open: w1, g: g1, zFrom: zExitOf(Bx), zTo: J.z, kind: kindFor(J.z - zExitOf(Bx)), stair: { y0: Bx.y0 - g1, y1: Bx.y0, x0: s1, x1: s1 + w1 } });
        By.open.push({ edge: 'x0', a0: s2, a1: s2 + w2 }); J.open.push({ edge: 'x1', a0: s2, a1: s2 + w2 }); conns.push({ axis: 'x', from: By.i, to: J.i, s: s2, open: w2, g: g2, zFrom: zExitOf(By), zTo: J.z, kind: kindFor(J.z - zExitOf(By)), stair: { x0: By.x0 - g2, x1: By.x0, y0: s2, y1: s2 + w2 } });
        J.entryPt = [(J.x0 + J.x1) / 2, J.y1 - 1]; J.rejoin = true; P = J; i += 3;
      } else { const R = placeAfter(P, plan[i] ? plan[i].type : chooseType(r, opts, area, null), 1); if (!R) { notes.push('ran out of room after ' + P.i); break; } P = R; i++; }
    }
    const endT = area === 'concert' && !opts.disabled.amphi ? 'amphi' : !opts.disabled.miniboss ? 'miniboss' : null; if (endT) placeAfter(P, endT, 1);
  } else if (opts.flow === 'spine') {
    // landings climb along one axis; terraces hang off the other back edge of each landing
    let P = first, ax = r() < .5 ? 'x' : 'y'; const used = {};
    for (let k = 0, tries = 0; k < opts.rooms && tries < opts.rooms * 3; tries++) {
      if (k > 0 && r() < .35) { const segT = pick(r, ['stairhall', 'ledge'].filter(t => !opts.disabled[t])); if (segT) { const Sg = newRoom(rooms.length, segT, zExitOf(P) + rf(r, 1, 2), 1, r); Sg.axis = ax; Sg.lampsLit = A.time !== 'morning'; Sg.lit = A.lit; Sg.spine = true;
        const cs = attach(r, P, Sg, ax, Sg.z - zExitOf(P), foot, { crossMin: ax === 'x' ? P.y0 : P.x0 }); if (cs) { rooms.push(Sg); foot.push(Sg, cs.stair); conns.push(cs); P = Sg; k++; continue; } } }
      const L = newRoom(rooms.length, 'reward', zExitOf(P) + rf(r, 3, 4.2), 1, r); L.type = 'landing'; L.L = 6; L.W = 6.5; L.axis = ax; L.lampsLit = A.time !== 'morning';
      const c = attach(r, P, L, ax, L.z - zExitOf(P), foot, { crossMin: ax === 'x' ? P.y0 : P.x0 }) || attach(r, P, L, ax, L.z - zExitOf(P), foot, null); if (!c) { ax = ax === 'x' ? 'y' : 'x'; continue; }
      rooms.push(L); foot.push(L, c.stair); conns.push(c); k++;
      // side terrace through the other back edge, at the landing's height or a few steps up
      const side = ax === 'x' ? 'y' : 'x', optional = r() < .3;
      let type = optional ? (specialPick(r, opts, area, used) || 'reward') : chooseType(r, opts, area, r() < .5 ? 'O' : 'M');
      if (TYPES[type].straight) type = 'court';
      const S = newRoom(rooms.length, type, L.z + rf(r, 1, 1.8), 1, r); S.axis = side; S.lampsLit = A.time !== 'morning'; S.lit = A.lit; S.optional = optional; if (optional) used[type] = 1;
      const c2 = attach(r, L, S, side, S.z - L.z, foot, opts); if (c2) { rooms.push(S); foot.push(S, c2.stair); conns.push(c2); S.side = true; L.gateBy = S.i; }
      P = L; if (r() < .25) ax = side;
    }
    const endT = area === 'concert' && !opts.disabled.amphi ? 'amphi' : !opts.disabled.miniboss ? 'miniboss' : null; if (endT) { const R = newRoom(rooms.length, endT, zExitOf(P) + 3.5, 1, r); R.axis = ax; R.lampsLit = A.time !== 'morning'; R.lit = A.lit; const c = attach(r, P, R, ax, 3.5, foot, opts); if (c) { rooms.push(R); foot.push(R, c.stair); conns.push(c); } }
  } else {
    let P = first;
    for (let i = 1; i < plan.length; i++) { let R = plan[i].door ? placeAfter(P, plan[i].type, plan[i].scale, null, { kind: 'door', doorIn: true }) : null; if (!R) R = placeAfter(P, plan[i].type, plan[i].scale); if (R && plan[i].door) R.run = true; if (!R) R = placeAfter(P, 'court', 1) || placeAfter(P, 'terrace', 1); if (!R) { notes.push('stopped at ' + P.i + ': no space for ' + plan[i].type); break; } if (R.type !== plan[i].type) notes.push(plan[i].type + ' did not fit after room ' + P.i + '; used a ' + R.type); P = R; }
  }
  // indoor side rooms: a door off a free stretch of a room's back edge into a building, optional and level
  if ((opts.indoorAs || 'side') !== 'path') { const p = Math.min(.6, (opts.indoor == null ? .18 : opts.indoor) * 1.4), inT = enabledTypes(opts, area, null).filter(k => TYPES[k].indoor && k !== 'concourse' && !TYPES[k].straight);
    if (inT.length) for (const R of rooms.slice()) { if (R.type === 'landing' || R.side || TYPES[R.type].indoor || TYPES[R.type].end || TYPES[R.type].straight || R.floor || ['rooftops', 'buskers', 'bandshell', 'melody', 'safe', 'overlook', 'bridge'].includes(R.type) || r() > p) continue;
      const type = pick(r, inT); for (const ax of r() < .5 ? ['x', 'y'] : ['y', 'x']) { const S = newRoom(rooms.length, type, R.z, .9, r); S.axis = ax; S.lampsLit = A.time !== 'morning'; S.lit = A.lit;
        const c = attach(r, R, S, ax, 0, foot, { kind: 'door' }); if (c) { rooms.push(S); foot.push(S, c.stair); conns.push(c); S.side = true; S.optional = true; S.sideOf = R.i; break; } } } }
  // build every room, then connectors, then spawns
  C.plan = []; C.district = opts.district == null ? 0 : opts.district; planCity(C, rooms, conns, r);
  for (const R of rooms) {
    R.wallCap = e => capFor(R, e, rooms); if (['plaza', 'court', 'terrace', 'market', 'grand'].includes(R.type)) pickNotch(C, R); if (C.r() < .45) R.wallFace = pick(C.r, C.A.facades);
    if (R.type === 'landing') { terrain(C, R, A.trim); parapets(C, R, .55); if (R.lampsLit !== undefined) { const [x, y] = [R.x1 - .8, R.y1 - .8]; lamp(C, R, x, y, R.z, R.lampsLit); } continue; }
    (BUILD[R.type] || BUILD.plaza)(C, R);
  }
  conns.forEach((c, k) => { c.k = k; buildConn(C, c, rooms); });
  for (const R of rooms) if (R.type !== 'landing') spawns(C, R);
  buildCity(C);
  for (const b of C.boxes) for (const k of ['top', 'sx', 'sy']) if (TILE_ALIAS[b[k]]) b[k] = TILE_ALIAS[b[k]];
  return { opts, area, A, rooms, conns, boxes: C.boxes, sprites: C.sprites, lights: C.lights, wires: C.wires, spawns: C.spawns, notes, plan: C.plan };
}
// how tall a wall on a back edge may be without hiding the next room behind it
function capFor(R, e, rooms) { let cap = 9; for (const Q of rooms) { if (Q === R || Q.z <= R.z) continue; const front = Q.x1 + Q.y1, edgeD = e === 'x0' ? R.x0 + (R.y0 + R.y1) / 2 : (R.x0 + R.x1) / 2 + R.y0; const d = edgeD - front; cap = Math.min(cap, Q.z - R.z + Math.max(0, d) * .53 + 1); } return cap; }

// the city around the stretch: a hillside that rises behind the path and falls away in front, never hiding a room
function subtract(a, holes) { let parts = [a]; for (const h of holes) { const next = []; for (const p of parts) { if (!(p.x0 < h.x1 && p.x1 > h.x0 && p.y0 < h.y1 && p.y1 > h.y0)) { next.push(p); continue; }
  if (h.x0 > p.x0) next.push({ x0: p.x0, y0: p.y0, x1: h.x0, y1: p.y1 }); if (h.x1 < p.x1) next.push({ x0: h.x1, y0: p.y0, x1: p.x1, y1: p.y1 });
  const ix0 = Math.max(p.x0, h.x0), ix1 = Math.min(p.x1, h.x1); if (h.y0 > p.y0) next.push({ x0: ix0, y0: p.y0, x1: ix1, y1: h.y0 }); if (h.y1 < p.y1) next.push({ x0: ix0, y0: h.y1, x1: ix1, y1: p.y1 }); } parts = next; } return parts.filter(p => p.x1 - p.x0 > .05 && p.y1 - p.y0 > .05); }
const DENSITY = { low: .62, terraces: .58, gardens: .3, concert: .45 };
// The ground around the path: within a district's reach the ground stays at the room's level (streets and
// squares you could walk out onto, buildings standing on it); further out it steps up behind and down in front.
function planCity(C, rooms, conns, r) {
  const A = C.A, kb = 0.53; // b/c of the game camera: metres of floor hidden behind each metre of height
  let x0 = 1e9, y0 = 1e9, x1 = -1e9, y1 = -1e9; for (const R of rooms) { x0 = Math.min(x0, R.x0); y0 = Math.min(y0, R.y0); x1 = Math.max(x1, R.x1); y1 = Math.max(y1, R.y1); }
  x0 -= 24; y0 -= 24; x1 += 18; y1 += 18;
  const foots = rooms.map(R => ({ x0: R.x0, y0: R.y0, x1: R.x1, y1: R.y1, z: R.zTop != null ? Math.min(R.z, R.zTop) : R.z, zt: R.zTop != null ? R.zTop : R.z, R }));
  for (const c of conns) { const Ar = rooms[c.from]; foots.push(Object.assign({ z: c.zFrom, zt: c.zTo, conn: true }, c.stair)); if (c.axis === 'x') foots.push({ x0: Ar.x0 - c.g, x1: Ar.x0, y0: Math.max(Ar.y0, rooms[c.to].y0), y1: Math.min(Ar.y1, rooms[c.to].y1), z: c.zFrom, zt: c.zFrom, conn: true }); else foots.push({ y0: Ar.y0 - c.g, y1: Ar.y0, x0: Math.max(Ar.x0, rooms[c.to].x0), x1: Math.min(Ar.x1, rooms[c.to].x1), z: c.zFrom, zt: c.zFrom, conn: true }); }
  const cap = (b, top) => { const u0 = b.x0 - b.y1, u1 = b.x1 - b.y0, depth = b.x0 + b.y0; for (const f of foots) { const fu0 = f.x0 - f.y1, fu1 = f.x1 - f.y0; if (fu1 < u0 || fu0 > u1) continue; if (f.x0 + f.y0 > b.x1 + b.y1) continue; top = Math.min(top, Math.min(f.z, f.zt) + (depth - (f.x1 + f.y1)) * kb - .15); } return top; };
  // ground level with a floor hides nothing; it only has to stay below rooms that sit lower behind it
  const capBelow = (b, top, fz) => { const u0 = b.x0 - b.y1, u1 = b.x1 - b.y0, depth = b.x0 + b.y0; for (const f of foots) { if (Math.min(f.z, f.zt) > fz - .1) continue; const fu0 = f.x0 - f.y1, fu1 = f.x1 - f.y0; if (fu1 < u0 || fu0 > u1) continue; if (f.x0 + f.y0 > b.x1 + b.y1) continue; top = Math.min(top, Math.min(f.z, f.zt) + (depth - (f.x1 + f.y1)) * kb - .15); } return top; };
  const cs = 5.2, dens = DENSITY[C.area] || .5;
  for (let gx = x0; gx < x1; gx += cs) for (let gy = y0; gy < y1; gy += cs) {
    const cell = { x0: gx, y0: gy, x1: gx + cs, y1: gy + cs }, cx = gx + cs / 2, cy = gy + cs / 2;
    let best = null, bd = 1e9; for (const f of foots) { const dx = Math.max(f.x0 - cell.x1, 0, cell.x0 - f.x1), dy = Math.max(f.y0 - cell.y1, 0, cell.y0 - f.y1), d = Math.hypot(dx, dy); if (d < bd) { bd = d; best = f; } }
    if (bd > 30) continue;
    const dd = ((best.x0 + best.x1) / 2 + (best.y0 + best.y1) / 2) - (cx + cy), fz = dd > 0 ? best.zt : best.z;
    const reach = (dd > 0 ? 7 : 13) * (C.district == null ? 1 : C.district), level = bd < reach;
    let t = level ? fz : fz + Math.max(-9, Math.min(5.5, dd > 0 ? Math.max(0, dd * .2 - 1.2) : dd * .2)) - (dd < 0 ? bd * .12 : 0) + (E3.h3(Math.round(gx), Math.round(gy), 5) - .5) * .6;
    for (const R of rooms) { if (R.void && overlaps(R, cell, 6)) t = Math.min(t, R.z - 7); if (R.view && overlaps(R, cell, 16) && (cell.x1 + cell.y1) < R.x0 + R.y0 + 2) t = Math.min(t, R.z - 1.5); }
    t = level ? Math.min(t, capBelow(cell, t, fz)) : Math.round(cap(cell, t) * 2) / 2; const onLevel = level && Math.abs(t - fz) < .05;
    const holes = foots.filter(f => overlaps(f, cell, 0)), parts = subtract(cell, holes), whole = !foots.some(f => overlaps(f, cell, 1));
    const ground = onLevel ? (C.area === 'gardens' ? (E3.h3(Math.round(gx), Math.round(gy), 9) < .5 ? 'lawn' : 'gravel') : C.A.floor === 'marbleTile' ? 'stoneTop' : 'paving') : E3.h3(Math.round(gx), Math.round(gy), 9) < .55 ? 'mossTop' : (C.area === 'gardens' ? 'lawn' : 'paving');
    const face = (E3.h3(Math.round(gx), Math.round(gy), 21) < .6) ? pick(r, A.facades) : A.retain;
    const P = { t, onLevel, parts, ground, face, building: null, sprites: [], boxes: [] }; C.plan.push(P);
    for (const p of parts) P.boxes.push({ x0: p.x0, y0: p.y0, x1: p.x1, y1: p.y1, z0: BOT, z1: t, top: ground, sx: face, sy: face, wins: .35, lit: A.lit, grime: false, vines: .4 });
    if (!whole) { if (!onLevel && parts.length && r() < .35) { const p = parts[0]; if (p.x1 - p.x0 > 2 && p.y1 - p.y0 > 2) P.sprites.push({ k: 'bush', x: (p.x0 + p.x1) / 2, y: (p.y0 + p.y1) / 2, z: t, w: 16, h: 7, style: A.bush, seed: ri(r, 1, 999) }); } continue; }
    if (r() < (onLevel ? dens * .8 : dd > 0 ? dens : dens * .65)) {
      const ins = rf(r, .3, 1.1), b = { x0: gx + ins, y0: gy + ins, x1: gx + cs - rf(r, .3, 1.1), y1: gy + cs - rf(r, .3, 1.1) };
      const top = Math.round(cap(b, t + (dd > 0 ? rf(r, 3, 6.5) : rf(r, 2.5, 4.5))) * 2) / 2;
      if (top - t >= 2.2) { const roof = pick(r, A.roofs), fac = pick(r, A.facades); P.building = b; P.boxes.push(Object.assign({}, b, { z0: t, z1: top, top: roof, sx: fac, sy: fac, wins: .4, lit: A.lit, vines: .4, seed: ri(r, 1, 9999), shops: onLevel || (bd < 5 && Math.abs(t - fz) < 1.6) }));
        if (roof === 'roofGarden' && r() < .5) P.sprites.push({ k: r() < .5 ? 'tree' : 'bush', x: (b.x0 + b.x1) / 2, y: (b.y0 + b.y1) / 2, z: top, w: 34, h: 40, style: A.tree, seed: ri(r, 1, 999) }); continue; }
    }
    if (onLevel) { // a little square: a tree in a pit, a bench or a lamp, mostly open paving
      const q = r(); if (q < .35) { P.boxes.push({ x0: cx - .7, y0: cy - .7, x1: cx + .7, y1: cy + .7, z0: t - .1, z1: t + .25, top: 'soil', sx: 'stoneTop', sy: 'stoneTop', grime: false }); P.sprites.push({ k: 'tree', x: cx, y: cy, z: t + .25, w: ri(r, 40, 56), h: ri(r, 48, 64), style: A.tree, seed: ri(r, 1, 999) }); P.block = [cx - .7, cy - .7, cx + .7, cy + .7]; }
      else if (q < .5) P.sprites.push({ k: 'bench', x: cx, y: cy, z: t }); else if (q < .6) P.sprites.push({ k: 'lamp', x: cx, y: cy, z: t, h: 58, lit: A.time !== 'morning' });
      continue; }
    // overgrown lot
    if (r() < .6) P.sprites.push({ k: 'tree', x: cx + rf(r, -1, 1), y: cy + rf(r, -1, 1), z: t, w: ri(r, 40, 62), h: ri(r, 46, 70), style: A.tree, seed: ri(r, 1, 999) });
    else if (r() < .6) P.sprites.push({ k: 'bush', x: cx, y: cy, z: t, w: ri(r, 14, 22), h: ri(r, 6, 9), style: A.bush, seed: ri(r, 1, 999) });
  }
  C.groundAt = (x, y) => { for (const P of C.plan) if (P.onLevel) for (const p of P.parts) if (x >= p.x0 && x <= p.x1 && y >= p.y0 && y <= p.y1) { if (P.building && x >= P.building.x0 && x <= P.building.x1 && y >= P.building.y0 && y <= P.building.y1) return null; return P.t; } return null; };
}
function buildCity(C) { for (const P of C.plan) { for (const b of P.boxes) C.box(b); for (const sp of P.sprites) C.spr(sp); } }

function inRect(q, x, y, m) { m = m || 0; return x >= q.x0 - m && x <= q.x1 + m && y >= q.y0 - m && y <= q.y1 + m; }
function walkZ(R, x, y) {
  for (const o of R.obs) if (x > o[0] && x < o[2] && y > o[1] && y < o[3]) return null;
  if (R.bridges) for (const b of R.bridges) if (inRect(b, x, y)) return R.z + .12;
  if (R.low) for (const c of R.low) if (inRect(c, x, y)) return null;
  if (R.type === 'rooftops') { if (R.planks) for (const q of R.planks) if (inRect(q, x, y)) return q.z; for (const q of R.roofs) if (inRect(q, x, y)) return q.z; return null; }
  const u = R.axis === 'x' ? x : y;
  if (R.type === 'ledge' && R.segs) { const rise = (R.zTop - R.z) / 2; for (let k = 0; k < R.segs.length; k++) { const [a, b, zz] = R.segs[k]; if (u < a - .01 || u > b + .01) continue; if (k > 0 && u > b - 1.35) { const st = Math.min(2, Math.floor((b - u) / .45)); return R.z + rise * (k - 1) + rise * (st + 1) / 3; } return zz; } return R.z; }
  if ((R.type === 'stairhall' || R.type === 'stairwell') && R.segs) { for (let k = 0; k < R.segs.length; k++) { const [a, b, h] = R.segs[k]; if (u < a - .01 || u > b + .01) continue; if (h != null) return h; const lo = R.segs[k - 1][2], hi = R.segs[k + 1][2]; return lo + (hi - lo) * (b - u) / (b - a); } return R.z; }
  if (R.floor) { const f = R.floor(x, y); return f == null ? R.z : f; }
  return R.z;
}
// per-room summary for the page: order, tension, rise, enemies
function summary(st) { return st.rooms.map(R => { const T = TYPES[R.type], en = {}; for (const s of st.spawns) if (s.room === R.i) en[s.key] = (en[s.key] || 0) + 1;
  const conn = st.conns.find(c => c.to === R.i); return { i: R.i, type: R.type, name: T.name, cls: T.cls, t: T.t, z: R.z, zTop: R.zTop, rise: conn ? conn.zTo - conn.zFrom : 0, conn: conn ? conn.kind : '', indoor: !!T.indoor, size: [R.x1 - R.x0, R.y1 - R.y0], enemies: en, feature: R.feature || '', optional: !!R.optional, side: !!R.side, branch: R.branch || '', rejoin: !!R.rejoin, from: conn ? conn.from : null, combat: T.combat !== false && R.type !== 'landing' }; }); }
root.ROOMKIT = { AREAS, TYPES, FLOWS, CONNS, generate, rngOf, summary, walkZ, inRect, alleyZ };
})(typeof window !== 'undefined' ? window : globalThis);
