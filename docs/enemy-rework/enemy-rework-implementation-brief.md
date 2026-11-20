# Enemy rework: implementation brief

> **Status (2026-11-06): implemented.** All five enemies are in the game as described here; see the
> *Enemies* section of `CLAUDE.md` for how the code is laid out. The points in section 7 were filled in
> with provisional values (section 8) that have not been reviewed.

Hand-off for the session that implements the reworked enemies. The look and motion were agreed
with the user on 2026-11-06 from a concept page. When this was written nothing was implemented in
Unity: the four enemy prefabs were still the placeholder circles and squares.

This brief says what was agreed, where the reference is, and what the work touches. It is not a
full plan; plan the details yourself against the code.

## 1. What is being built

Five enemies made of orchestra instrument parts, replacing the placeholders:

| ID | Enemy | Takes over from | Size | Role |
|---|---|---|---|---|
| E-1 | Sousaphone stomper | `StomperEnemy` | about 2.1 m tall, 1.7 m wide | Slow tank. Stomp AoE, plus a long air blast |
| E-2 | Nyatiti flyer | `FlyerEnemy` | 1.7 m span, hovers at about 1.15 m | Curved swoop attacks, hard to predict |
| E-3 | Cornet swarmer | `GruntEnemy` | 0.65 m tall | Weak, fast, comes in packs. Quick single jabs |
| E-4 | Bassoon shooter | `ShooterEnemy` | 2.2 m tall, thin | Keeps its distance and shoots air bursts |
| MB-1 | Trombone mech | new class | about 3.8 m to the valve caps | Miniboss. Chain punch; phase 2 adds a walking spin |

Each is a **real-time 3D model made of rigid parts** (tubes, bells, valves, rings), drawn by the
world camera into the pixel target like the voxel rooms, lit by the same palette-ramp model, and
casting a real shadow. They are not sprites. Animation is code moving the parts.

## 2. Reference material

| What | Where |
|---|---|
| The user's design table (idea, challenge, counterplay, visual notes per enemy) and pen sketches | `WIP_Concepts/enemy_concepts/` |
| The agreed concept page, live | https://claude.ai/artifact/4rDHYaoF5HX8P4nneCedou (private to the user) |
| The same page as source | `docs/enemy-rework/mock/`: `page.src.html` (text and UI), `engine.js` (stand-in renderer), `models.js` (the enemies) |
| Stills of every enemy and attack | `docs/enemy-rework/plates/` |

To open the page locally: `node docs/enemy-rework/mock/build.js`, then open `mock/concept.html`.
To render more stills: see the usage comment at the top of `mock/sheet.js`.

How to read `models.js`, which is the nearest thing to a spec:

- **Model functions** (`cornet`, `tuba`, `nyatiti`, `bassoon`, `mech`, `mechArm`): the part list
  for each enemy, with every dimension in metres. Model space is +y forward, +x the model's right,
  +z up, origin on the ground. `p.stage` 1 and 2 show which parts each damage stage removes.
- **Pose functions** (`tubaMove`, `tubaStomp`, `tubaBlast`, `nyaHover`, `corKick`, `basShoot`,
  `mechIdle`, `mechStep`, ...): the animation curves, in seconds.
- **`ACT`**: the attack vignettes. Timings, ranges, warning shapes and how the enemy moves during
  the attack are all here.
- **`engine.js`** is only a stand-in for the game's renderer; do not port it. Its primitives
  (`tube`, `bell`, `ring`, `ellip`, `box`) show the shapes the meshes need, and `Stage.prototype.end`
  shows the extras actors use on top of the room lighting (see section 5).

The mock's gameplay numbers (ranges, timings, speeds) were chosen to look right in a loop. Treat
them as starting values, and keep the existing classes' tuned values where they already work.

## 3. Agreed with the user

- Real-time models, not drawn or pre-rendered sprites.
- Poses update on twos (12 fps). Position still moves smoothly.
- A one-pixel dark outline round every actor.
- Sizes as in the table above.
- Colour comes from the existing ramps: Brass for brass, Rust for wood, Twilight for ebony,
  Concrete for steel. Rose neon is for enemy eyes and charge glows; jade stays the player's.
- Attack warnings are red, not rose: rose blended into the Line 2 and Fog Crown floors.
  `Enemy.telegraphColor` is already red, so the game may need no change; check it on those two tiers.
- Damage removes decorative parts in two stages. Parts that telegraph an attack never come off.
- Per-enemy points are in section 4.

## 4. The enemies

Frame counts are at 12 fps. Dimensions and exact curves are in `models.js`.

### E-1 Sousaphone stomper
- **Build:** blank bell head tilted up and forward (its dark inside is the face), belly wrapped in
  the big coil worn diagonally, two more pipe loops, four chest valves, short telescoping slide
  legs on upturned bell feet, hanging pipe arms with small bell hands. A second, smaller bell on
  its back, leaning away from the head, is the air blast horn.
- **Surface:** small patches of green patina, steel ferrules, rivets. The top of the head bell's
  rim sags very slightly, lower on one side, as a faint brow. Keep it subtle.
- **Stomp walk:** 10 f a step; the foot lifts slowly and drops fast, the body rolls away from the
  lifted foot and squashes on landing.
- **Stomp attack:** rear up 9 f (warning disc fills, about 2 m radius), hop and slam 4 f, recover 6 f.
- **Air blast:** it bows forward until the back horn is level with the player (9 f), charges with
  the horn throbbing and glowing (16 f), fires (3 f, recoil 0.35 m), then stands up slowly (12 f).
  The warning is a long narrow wedge: 8.5 m, about 11° either side. The user asked for long range
  with a narrow end, and intends this attack for when it cannot reach the player or the player
  stands still (see their table).
- **Damage:** stage 1 loses a hand bell and a chest valve; stage 2 the big coil snaps open and the
  head bell is knocked askew.

### E-2 Nyatiti flyer
- **Build:** bowl body with a skin face and two sound-hole eyes with rose pupils; two lyre arms up
  to an arched yoke; the two fans of strings are the wings; small claws made of violin-bow parts.
- **Agreed liberty:** the yoke is split at a centre hinge so the wings can flap.
- **Shape problem to keep solved:** it is flat, so it leans back and sweeps its wings to stay
  visible edge-on to the camera.
- **Hover:** wings flick between two angles every frame, strings alternate bright and dim, jittery.
- **Swoop:** cue 11 f (stops, rears, wings snap up, claws unfold; dots on the ground show the
  curve), dive 8 f along the curve at waist height, brake 9 f and briefly still, turn 7 f.
- **Damage:** stage 1 three strings snap on one wing; stage 2 that wing's yoke breaks and a claw goes.

### E-3 Cornet swarmer
- **Build:** an upside-down U of two slim bells, mouth down, hinged at the top; the valve block
  hangs between them as the face with two spit-valve eyes; the mouthpiece curls up behind as a tail.
- **Scurry:** the legs scissor about the hinge, about three strides a second.
- **Jab:** rear back on one leg 3 f, bell kick 1 f with a short lunge, land 4 f, then back off.
- **Damage:** no stages. On death it splits at the hinge into two bells and the valve block.
- About 13 px tall in the wide view, so the read is two bright bells and two rose dots.

### E-4 Bassoon shooter
- **Build:** bassoon body with steel bands and an ivory bell ring, mouth tube pointing forward at
  chest height, bocal curling under it, four tone holes in a line above the mouth; legs are two
  clarinets with a knee at the middle joint and bells for feet.
- **Move:** springy hops; the body stays stiff and the knees bounce.
- **Shoot:** inhale 13 f (crouch, lean back, tone holes light rose one by one as a charge meter,
  line warning fills), fire 1 f, recoil hop 4 f, reset.
- **Projectile:** a pale core in a red collar with a dark outline. The user asked for it to be
  obvious and clearly outlined.
- **Damage:** stage 1 the bell joint and ring; stage 2 the wing joint, bocal and keywork.

### MB-1 Trombone mech
- **Build:** the user wants it to read clearly as instrument parts. Legs are pairs of slide tubes
  with rotary-valve knees on copper-toned bell feet. A tube hip carries a turret of three coil
  rings. The torso is eight parallel tubes round a dark core, joined end to end by crooks, strapped
  with steel bands, with a flared bell at each shoulder. Three large piston valves with wide flat
  caps are the head, sized after the sketch.
- **Arms:** each hangs from a bolted rotary cap inside the shoulder bell. Outer slide tubes, an
  inner pair that telescopes, a thin third tube with a tuning loop, and a block fist with three
  valve knuckles on a chain.
- **Legs and torso turn separately:** the torso snaps round 360° on the turret while the feet stay planted.
- **Expression:** the head valves press and pop; idle, it snaps the turret to a new angle every
  second or so and pumps its slides.
- **Chain punch:** lock on 5 f (turret snaps to the target), wind up 10 f (arm ratchets up, line
  and disc warnings fill), fire 2 f (fist is at the target almost at once, impact ring), reel in
  14 f (the opening to attack).
- **Spin, phase 2:** warning 14 f (danger disc of about 3.5 m fills, arms swing out and pay out
  chain), spin about two and a half turns while taking slow strides toward the player at about
  half walking speed with the disc moving with it, then wind down.
- **Damage:** stage 1 two torso tubes and a shoulder bell; stage 2 two more tubes, the other bell,
  a band, and one head valve sheared to a stump. Both arms stay on.

## 5. What the work touches

- **Actor shader.** `CityBlock` relies on occlusion baked into voxels and `CitySprite` is for
  flat cut-outs. Actors need a mesh shader built on `CityRamp.hlsl`: palette index per material,
  sun with the shadow map, the room's point lights, shadow-caster and depth passes. The mock adds
  on top: a specular step for brass, darker bell interiors, a one-step darkening where one part
  overlaps another, emissive eyes and glows, and E-1's patina as blocky cells fixed to each part.
- **Outline.** Nothing in the rooms has one. It has to be a pixel wide in the low-resolution target.
- **Meshes.** The parts are swept tubes, flared bells, rings, ellipsoids and boxes. Generating
  them in an editor builder fits the project's rule that prefabs come from code; `models.js` gives
  the dimensions. Parent models under `View.ModelRotation`.
- **Prefabs.** `RunSceneBuilder.BuildEnemyPrefabs` builds the four placeholders from sprites under
  an upright frame. The new ones replace those. The blob shadow goes, since models cast real ones.
- **`Enemy` base class.** Hit flash tints a `SpriteRenderer` (`body`), hit squash scales `visual`,
  and the health bar hangs in the upright frame. All three assume sprites and need a mesh equivalent.
- **Animation.** A rig component per enemy that poses the parts from the enemy's state, stepped at 12 fps.
- **Behaviour.** E-1 to E-4 keep their classes' state machines with changes: E-1 gains the air
  blast, E-2's dash becomes a curved swoop, E-3 is smaller and weaker than the grunt and spawns in
  larger packs, E-4 backs off with spring hops. MB-1 is a new class.
- **MB-1 plumbing.** `EnemyKind` and `CityKit.enemyPrefabs` have four slots; the Room Editor's
  spawn list and the wave tables (`RunSceneBuilder`, `CityMockImporter`) need the new kind.
- **Damage stages.** Detach parts at two health thresholds and drop them as loose pieces.
- **Sorting.** The player is still a sprite in a `SortingGroup`; check it sorts correctly against
  depth-written models.
- **Tests and docs.** `PlayerAndEnemyTests` and the run playthroughs load the enemy prefabs.
  Update CLAUDE.md's Layout, Enemies and View sections in the same change.

## 6. Suggested order

Build one enemy end to end first, E-3 (the simplest model and behaviour): shader, outline, mesh
builder, rig, base-class changes. Show the user screenshots of it in a city room before building
the other four. Then E-4, E-2, E-1, and MB-1 last.

## 7. Not decided

- Health thresholds for the damage stages. Two-thirds and one-third are my suggestion, not agreed.
- All balance: HP, damage, speeds, pack sizes, MB-1's stats, collider radii for E-3 and MB-1.
- Which rooms and waves get MB-1, and whether phase 2 is a variant enemy or a health phase.
- The optional ideas in the user's table (E-1 taking less knockback, E-2 more vulnerable in the
  swoop, E-3 taking more knockback, E-4 dodging notes).
- Sound. Nothing here covers Wwise.
- Whether meshes stay generated or are later remodelled by hand.

## 8. Provisional choices made while implementing (not reviewed)

- Damage stages at two thirds and one third of health (`Enemy.stageHealth`).
- Balance: cornet 34 HP, 5 damage, in packs of three per old grunt spawn; nyatiti 40 HP, 8 damage; bassoon
  60 HP, one 12-damage shot per inhale; sousaphone 260 HP, stomp 15, air blast 24 (8.5 m, 11.5° either
  side, 9 s cooldown, used when the player stands still for 1.5 s or it has not stomped for 6 s); mech 700
  HP, punch 22 (1 m impact radius, up to about 9 m), spin 14 per hit (3.5 m radius). Collider radii:
  cornet 0.28 m, mech 0.95 m.
- MB-1 appears in the last wave of `Run_Demo`'s Arena and of Fog Crown. Phase 2 is a health phase (the spin
  unlocks at half health); `MechEnemy.hasPhaseTwo` turns it off for a variant without it.
- None of the optional ideas (knockback differences, swoop vulnerability, the bassoon dodging) and no sound.
- Actors take a key light from the camera's left in addition to the room's sun, as on the concept sheet;
  with the room's sun alone (side or back light in every tier) they sat mostly in shadow.
- The fist hurts on the way out and where it lands, not on the reel-in.
- Meshes stay generated (`EnemyPrefabBuilder`).
