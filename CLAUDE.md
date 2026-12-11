# SynthGame

Hades-style top-down roguelite where the weapon is a synthesizer. Gameplay (C#) and
sound (Wwise Synth One voices driven by RTPCs) are built from the same patch data, so
what you hear is what the weapon does.

- Unity **2022.3.20f1**, **URP 14** (3D Universal Renderer), 2D physics, old Input Manager (`Input.GetKey`), IMGUI for HUDs
- **2.5D**: gameplay runs on the XY plane in 2D physics; the view is a fixed Hades-style three-quarter
  orthographic camera (45° yaw, see *View*) rendered on a coarse pixel grid (see *Pixel view*)
- Wwise **2023.1** integration; Wwise project in `WwiseSynthTest_WwiseProject/`, soundbank `Main`
- Art direction: "Mountain City, Overgrown" (`docs/art-direction/`). The **city rooms** are voxel rooms in
  that look (palette-ramp lighting, lookbook tiles and sprites), built from `RoomLayout` assets you edit
  with the **Room Editor** (see *City rooms*). The enemies are real-time 3D models made of instrument
  parts in the same look (see *Enemies*; design in `docs/enemy-rework/`: brief, concept mock sources,
  plates). The player is a model built the same way (a small faceless cloaked figure carrying the synth;
  semi-placeholder, see *Player model*). The training dummies are still placeholder sprites standing upright, and the
  older demo scenes still use lit cubes (`RuntimeArt`, `SceneBuildKit`, `Assets/Game/Demo/Art` incl.
  generated `Materials/`)

> **Keep this file current.** When you add a system, folder, scene, Wwise event/RTPC,
> test suite or workflow step, or change how an existing piece works, update the
> matching section here in the same change. Remove anything that is no longer true.

## Layout

New code lives in `Assets/Game/` under the **`SynthGame` asmdef** (references
`AK.Wwise.Unity.API`, `Unity.TextMeshPro`, the URP runtime). Editor-only builders are in `Assets/Editor/`.

| Folder | What's there |
|---|---|
| `SynthWeapon/Model/` | Pure C#, no scene dependencies, unit-tested. `SynthPatch` (the build: shape, waveforms, `SynthDevice` knobs, `Rack`, mod slot), `EnvelopeShape` (Pluck / Pad / Swell, incl. which stages are knobs and their ranges, and per-shape projectile speed/range/size scales), `EnvelopeRunner` (ADSR state machine → hit events), `ToneModel` (harshness H from waveform + detune cents), `SignalChain` (`HitSpec`, runs hits/tone through the rack), `PatchStats` (snapshot derived from a patch's live knob values), `TraceStyle` (what a note's oscilloscope trace draws, from the patch + rack), `DpsEstimator`, `SynthTuning` (ScriptableObject holding every balance number, shapes and module defs) |
| `SynthWeapon/Model/Music/` | The melody the weapon follows. `MidiFile` (minimal Standard MIDI File reader: notes, tempo map → ms), `MelodyTrack` (ScriptableObject: notes in ms, loop length, notes that start together form a *group*), `MelodySequencer` (music time → the note a shot plays) |
| `SynthWeapon/Model/Rack/` | The rack. `KnobDef`/`Knob` (span + rolled window + value), `Rarity`, `ModuleDef` (module types + knob defs, `KnobIds`), `ModuleInstance` (a drop: rarity, level, knobs, LFO target), `Rack` (device order, insert/move/replace), `SynthKnobs`/`SynthDevice`, `RackLayout`/`DeviceSlot` (rack resolved against tuning, live values), `RackModulator` (LFOs), `RackEffects` (gameplay of each effect), `ModuleInventory` + `RackEditing` |
| `SynthWeapon/Model/Stages/` | The Signal Stages rules (see *Signal Stages*). `StageRoles` (each module kind's role: Note / Hit / Split / Spawn / Modifier / Routing), `SignalSpec` (a signal before it exists: kind, depth, numbers, hooks), `StageProgram` (reads the rack into stages, makes children when a hook fires, gain + clipping, the HUD's description) |
| `SynthWeapon/Runtime/` | MonoBehaviours. `EnvelopeWeapon` (runs the envelope + LFOs, fires `NoteProjectile`s, owns the inventory), `NoteTrace` / `WaveRing` (oscilloscope trail and impact ring), `SynthVoice` (the held note's Wwise voice), `SynthAudio` (all Wwise calls), `MusicConductor` (plays the music event, its play position is the melody's clock), `RackAudio` (rack → Wwise slot busses), `DamagePool` (Reverb pools), `SynthPlayerInput` (mouse → weapon; UI blocks it via `SetBlocked`), `SignalStageRunner` (runs the stage rules in the world: launches signals, fires hooks, beat clock, voice budget) with `SignalPool` / `SignalEcho` (the still signals; `NoteProjectile` is the moving one) |
| `Actors/` | 3D actor models made of rigid parts. `ActorDraw` (the concept mock's matrix stack + primitives: tubes, bells, rings, ellipsoids, boxes, wires; one model function both builds the part meshes and poses them), `ActorMat` (palette entry + shine per material), `ActorRig` (base rig: poses the parts at 12 fps, facing, hit flash, damage stages, scatter on death), `ActorDebris` (a part that fell off), `ActorGhost` (a fading dithered copy of a model: dash afterimages), `Anim` (curve helpers) + `ActorParts` (valves) |
| `Combat/` | `Health`, `Damageable` (`TakeHit(DamageInfo)` returns false when `Invulnerable`), `DamageInfo`, `DamageNumbers`, `TrainingDummy`, `DamageOverTime` (Decay ticks) |
| `Player/` | `PlayerController` (WASD, 8-way dash with i-frames, hurt/death; drives the rig), `PlayerRig` (the player's model + pose curves), `FollowCamera` (follow + `Shake`). Part meshes in `Player/Models/` are **generated** |
| `Enemies/` | `Enemy` base (spawn-in, hit flash, health bar, damage stages, separation, pathing helpers, telegraph tracking) and the five enemies: `GruntEnemy` (E-3 cornet swarmer), `FlyerEnemy` (E-2 nyatiti), `ShooterEnemy` (E-4 bassoon), `StomperEnemy` (E-1 sousaphone), `MechEnemy` (MB-1 trombone mech, miniboss), plus `EnemyProjectile`. `Rigs/` holds each one's model + pose curves (`CornetRig`, `NyatitiRig`, `BassoonRig`, `SousaphoneRig`, `MechRig`). Prefabs in `Enemies/Prefabs/` and part meshes in `Enemies/Models/` are **generated** |
| `Rooms/` | `RunManager` (linear run: lobby → rooms, fades, heal on clear, restart; or the generated city: `StartGenerated`), `Room` (waves, spawn markers, door; `Configure` for rooms built at runtime), `RoomDoor`, `RoomNavGrid` (+ static `Obstacles`), `LowObstacle`, `RunHUD` |
| `City/` | Voxel rooms. Pure data, EditMode-tested: `VoxelGrid` (0.5 m cells, RLE storage, ray picking), `RoomMap` (floor / obstacle / pit per column, reachability, collider rectangles), `VoxelMesher`. Assets: `CityKit` (palette + ramp links, tiles, block types, sprites, tier presets, enemy prefabs, the run's room list; in `Resources/SynthGame/`), `RoomLayout` (one room; the lookbook rooms are in `City/Rooms/`), `TierLook`. Runtime: `VoxelRoom` (builds a room from its layout), `CityLighting` (shader globals), `PixelView` (pixel-grid camera rig), `ActorOutline` (the pixel view's render passes for actor models: outline + overlap darkening, the player through walls) |
| `City/Generator/` | The generated city (see *Generated city*), pure C#, EditMode-tested: `StretchGenerator` (+ `.Rooms`, `.Connectors`, `.Spawns`: planner, room builders, connectors and city backdrop, waves), `StretchModel` (`Stretch`, `StretchRoom`, `StretchConn`, `GenBox` / `GenSprite` / `GenLight` / `GenSpawn`, generator space ↔ world: `GenSpace`), `WalkMap` (floor height + what blocks feet or shots per 0.25 m), `RoomCatalog` (areas + room types; asset in `Resources/SynthGame/`), `StretchSettings` (the run's knobs, PlayerPrefs), `RoomVariants` (authored rooms placed into a stretch) |
| `City/Runtime/` | `StretchWorld` (a stretch in the scene: meshes, props, lamps, colliders, a `Room` per fight, veils, dissolving interiors and alleys, the level's `Ground`), `StretchMesher` (generator boxes → CityBlock meshes, Room Kit face texturing), `Veil` (red gate sealing an opening while its room fights), `Atmosphere` (time of day + weather: look, settled snow / wet ground, rain / snow / dust particles; T / Y and the pause menu) |
| `Common/` | `GameSettings` (music / synth volume and the depth lean level in PlayerPrefs; `SynthAudio.SetVolume`, `MusicConductor` and `PixelView` read them), `DepthLean` (the view's depth lean: state, the same formula as `CityLean.hlsl`, and its inverse for aiming), `View` (2.5D convention: camera yaw + pitch, height axis, upright frames, screen-relative input, ground picking), `Ground` (floor height under a ground point; flat unless a level registers a provider; `SurfaceAt` for noclip), `StandOnGround` (draws an actor on that floor), `HudVisibility` (Hide HUD), `RuntimeArt`, `Fx` (bursts, rings, gusts, afterimages), `Telegraph` (disc / wedge / line / dots attack warnings) |
| `Demo/` | `RackHUD` (always-on rack strip: devices, knobs, inventory, drag/drop, dev panel incl. noclip, no damage, Hide HUD), `DemoHUD` (help box, HUD toggle), `PauseMenu` (Esc: freezes time, blocks weapon input; resume, the volume sliders, time + weather, depth lean Off / Subtle / Strong, a new stretch), `LaunchMenu` (city demo: city run + its settings cog, lookbook rooms, training room), `StretchSettingsPanel` (the city run's settings), `Faceplate` (the HUDs' shared look, see *HUD look*), `HudDraw` (IMGUI helpers), `RangeIndicator` |
| `Resources/SynthGame/` | `WaveTrace.shader` (URP unlit, screen-blended; loaded by `NoteTrace.SharedMaterial`), the city shaders `CityBlock` / `CitySprite` / `CityActor` (+ `CityRamp.hlsl`, `CityLean.hlsl`), `LeanSprite` (Sprites/Default-like, leans: wires, veils), `ActorOutline`, `ActorHidden` (the player behind walls), `ActorGhost`, `CitySky`, `PixelPresent`, `CityKit.asset`, `RoomCatalog.asset`, and `Fonts/` (Chakra Petch, Share Tech Mono; OFL, licences alongside) |
| `Data/` | `SynthTuning.asset`, `Music/*.mid` (melodies; imported as `MelodyTrack` by `Assets/Editor/MidiMelodyImporter`), `NoFriction.physicsMaterial2D`, `Rendering/` (URP pipeline + renderer, generated by `RenderSetup`) |
| `Tests/EditMode`, `Tests/PlayMode` | NUnit suites in their own asmdefs |

Editor code for the city is in `Assets/Editor/City/`: `CityMockImporter` (+ `MockData/city_mock.json`),
`RoomKitImporter` (+ `MockData/room_kit.json`), `CitySceneBuilder`, `RoomEditorWindow`, `RoomGeneratorWindow`, `RoomVariantBaker`. `Assets/Editor/EnemyPrefabBuilder.cs` builds the enemy prefabs.

**Legacy prototype** (Assembly-CSharp): `Assets/Synth.cs`, `soundTest.cs`, `PlayerMovement.cs`,
`CameraFollow.cs`, `Projectile/`, `CompScripts/`, `UI_Elements/`, `DEPRECATED_SCRIPTS/`.
Used only by `Assets/Scenes/SampleScene.unity`. Leave it working; don't build new features on it.

## How the pieces fit

**Weapon.** `SynthPlayerInput` sets `EnvelopeWeapon.Gate` (LMB held), `SpecialHeld` (RMB)
and `AimDirection` each frame. `EnvelopeWeapon` ticks an `EnvelopeRunner`; its events
(burst, sustain ticks, release shot…) become `HitSpec`s, which `SignalChain` runs through
the rack's effects (see Rack). Each hit spawns a `NoteProjectile` that
sweeps a circle cast and calls `Damageable.TakeHit`.

Damage = envelope stage base × level → rack effects → ×(1 + `harshDamageBonus`·H) →
crit roll (pure tones crit more) → cut off at the tone's range (harsh = shorter).
All coefficients come from `SynthTuning`; `SynthTuning.Fallback` is used when no asset is assigned.

**Note visuals.** Each note draws its patch's waveform behind it as a faint oscilloscope
trace (`NoteTrace`, a flat ribbon at shot height filled by `WaveTrace.shader`) and rings the
waveform around a circle on impact (`WaveRing`, rate-limited per target). `TraceStyle.From(stats)`
maps the patch to the trace: oscillators sum (detune makes it beat), pitch sets cycles per metre,
pulse width thins squares into needles, harshness adds jitter, and the rack's effects apply in
order (Distortion clips, Filter rounds, Compressor flattens height, Reverb lengthens the
phosphor afterglow; Delay echoes are dashed). The coloured head dot stays the readable hitbox;
traces dim as more are alive (`NoteTrace.Density`) so multishot doesn't wash out the screen.
If the shader can't load, notes fall back to a plain `TrailRenderer`.

**Rack.** `[LFO…] → SYNTH → FX → FX → FX`, max 3 modules; only LFOs may sit before the synth.
Every knob has a span (`KnobDef`) and exposes a window of it: modules roll the window centre
on drop, rarity and level widen it (`SynthTuning.KnobWidth`); the synth's knobs level the
same way. Effects transform `HitSpec`s in order (Delay echoes, Distortion lifts levels,
Chorus fans voices, Compressor evens levels, Reverb moves damage into a `DamagePool`) and
the tone in order (Distortion/Chorus add harshness, Filter tames it): order matters around
the non-linear effects, like real audio. An LFO sweeps one chosen knob of the device after
it inside that knob's window; `EnvelopeWeapon` ticks `RackModulator` and recomputes
`PatchStats` every frame while any LFO has a target. Shape semantics: Pluck attack/decay set
wind-up/cadence (longer = bigger bursts), Pad release keeps streaming, Swell release is a
reload (`releaseIsReload`). Pulse width only matters on square oscillators (thin = small/fast).

**Editing** happens anywhere through `RackHUD` (no patch bay). After changing order,
contents, levels, shape or waveforms call `EnvelopeWeapon.RackChanged()` (rebuilds the
layout, raises `PatchChanged`); after turning a knob via `DeviceSlot.Set` call `KnobsChanged()`.
Starter modules go into the inventory; the F1 dev panel spawns any module at any rarity.

**Signal Stages** (branch `feature/signal-stages`, design page 2 of the "SynthGame Build Ideas" artifact) is a second way
of reading the rack, switched by `EnvelopeWeapon.signalStages` (on in the generated demo scenes, F1 dev panel toggles it;
off = the classic chain above, which tests that build their own weapon still use). It holds `SynthTuning.stageSlots` (5)
modules after the synth, and each module only says what it does to a generic *signal*; the rules say how they combine:
1. Everything is a signal (`SignalSpec`): notes (`NoteProjectile`), pools (`SignalPool`, hit every `stagePoolTick`) and
   echoes (`SignalEcho`, wait then hit once, following the enemy they came from).
2. Read left to right: **Note** modules (Filter, Pitch, Spatial, Phaser) change how the current signal moves (still
   signals grow/drift/creep instead), **Hit** modules (Distortion, Compressor, Bitcrush, Decay) change what its hits do,
   a **Split** (Chorus) makes copies (still ones go onto an arc ahead) and the rest applies to every copy.
3. A **Spawn** (Reverb → pools, Delay → echoes, Arpeggiator → notes at the nearest enemy) ends the stage: it adds a hook
   (on hit / when it ends / on the beat) and everything to its right belongs to the children.
4. Children's damage is a share of the parent's.
5. A **Modifier** drives the device to its right (LFO and Envelope a knob, chosen by `lfoTarget`; Gate makes a Spawn
   fire on end, Clock on the beat); one in the last slot wraps to the first device after the synth (`RackLayout.ModTarget`,
   only when `RackLayout.StageRules`). **Routing**: Feedback sends a signal back to slot 1 once (children inherit that).
6. Budgets: `stageVoices` live signals (the runner cuts the oldest), gain (each `ModuleDef.gainDb` adds to
   `stageGainStart`; above 0 dB the rack clips: `clipDamage`, `clipLife`) and `stageMaxDepth`.
The beat is the melody's (`MelodyTrack.bpm` on the conductor's clock), else `beatFallbackBpm`. Hit effects use
`Enemy.Slow` and `DamageOverTime`. `RackHUD` colours headers by role and shows the stages, gain and voices above the
inventory. Module kinds after Reverb in `ModuleKind` only do something under these rules and have no Wwise effect;
`RackAudio` gives the three slot busses to the first three devices that have a ShareSet (`StageRoles.HasShareSet`).
After adding modules to `ModuleDef.Defaults()` run `tools/unity.sh method SignalStagesTuning.ApplyFromCommandLine`
(adds missing modules and gains to the asset without resetting tuned ones).

**Audio.** C# owns the envelope clock: `SynthVoice` posts `Synth_Play` once and then
drives `Synth_VolumeRTCP` every frame from the runner's level, so sound and damage can't
drift. `SynthAudio` sets every RTPC **on a specific game object** (never global) so the
held voice, flying note voices (`Projectile_Play/Stop`) and impacts (`Impact_Play`) can
carry different patches. `SynthAudio.Muted = true` lets tests run without Wwise.
The rack is audible through three busses in series (`FX_Slot1 → FX_Slot2 → FX_Slot3`, all
player synth sounds output to Slot1): `RackAudio` puts the effect ShareSet of each post-synth
slot onto its bus with `SetBusEffect` and sends knob values as global RTPCs (an exception to
the per-object rule: those busses carry only the player).

**Music and melody.** A track is two files on one timeline: the backing audio and a `.mid` of its melody
exported from the same session from the same bar. `MidiMelodyImporter` turns the `.mid` into a `MelodyTrack`
with times in ms (importer options: **BPM** (Ableton clip exports carry no tempo, so set it to match the audio),
track, channel, length in bars, loop, chord window). `MusicConductor` (one per scene, `MusicConductor.Active`)
holds the `MusicTrack` list (name, melody, Wwise events, dev `AudioClip`) and plays one: the audio's play
position is the melody's clock (`ClockSource`: Wwise segment position via `SynthAudio.PlayMusic` /
`TryGetMusicPosition` when the track has an event; otherwise the `AudioSource`'s sample position for a clip;
otherwise an internal looping clock, as in tests), so nothing depends on BPM at runtime. Today the tracks are
`.wav` + `.mid` pairs in `Data/Music/` (Dest 110.94 BPM, Genn 130, Ggmemge 100, plus the silent `DemoMelody`),
listed in `SceneBuildKit.MusicTracks`; Unity audio is enabled for this (the Wwise project has no music yet).
The F1 dev panel has a music player: switch tracks, stop/restart, and see the bar, the current chord, the note
the next shot will play and the clock in use. Each time the envelope starts a note (`EnvelopeRunner.NoteCount`),
`EnvelopeWeapon.FollowMelody` takes `MelodySequencer.Next`: the last group the melody played
(`melodyLookaheadMs` early), stepping through a chord's notes in file order and wrapping; the step
resets when the melody moves on. Held sustained notes re-pitch when it moves (`heldNotesFollowMelody`).
The result is `EnvelopeWeapon.CurrentVoice` (held voice, projectiles, impacts, trace; echoes keep the
pitch they were played with). The synth's **Octave** knob (−3…+3, a testing aid, not a shipping knob) shifts the notes by whole octaves;
without a conductor the synth plays `SynthKnobs.DefaultPitchHz` (330 Hz) shifted the same way.

**Enemies.** Five enemies made of orchestra instrument parts (agreed look and motion:
`docs/enemy-rework/`). Each is a 3D model of rigid parts (tubes, bells, valves, rings) drawn by the world
camera into the pixel target, lit by `CityActor.shader`, casting a real shadow, with a one-pixel dark outline.
- **Model = code.** A rig's model function (ported from `docs/enemy-rework/mock/models.js`, same space:
  +y forward, +x right, +z up, metres) declares parts on `ActorDraw`: `if (d.Part("Name", show:, drop:)) { primitives }`.
  `EnemyPrefabBuilder` runs it once in build mode to make the part meshes and the prefab; at runtime
  `ActorRig` runs it in pose mode twelve times a second ("on twos") and moves the part transforms, so
  poses step while the body's position moves smoothly. **Every `Part()` call must be reached in the same
  order whatever the pose** (hide with `show`, never skip); after changing a model function rebuild the
  prefabs. Tubes are kept at least a pixel wide (`ActorDraw.MinRadius`); strings are one-pixel lines.
- **Enemy ↔ rig.** `Enemy.Think` state machines set plain fields on their rig (`mode`, `modeTime`, ...) and
  call `FaceTowards`; the rig picks the pose curve. `Enemy` also drives the hit flash (`_Flash` on the
  actor's own material instance), the hit squash (scale of the `Model` root, which is y-up under
  `View.ModelRotation`), the health bar (its own upright frame above the head) and **damage stages**:
  at 2/3 and 1/3 health (`stageHealth`) the rig hides the decorative parts the model marks for that stage
  and drops them as `ActorDebris`; parts that telegraph attacks never come off. On death every part scatters.
- **Look.** Vertex colour is the material (`ActorMat`: palette index, specular, patina, unlit/inside flags).
  Colours come from the ramps (Brass, Rust for wood, Twilight for ebony, Concrete for steel); rose neon
  (`ne0`) is for eyes and charge glows, jade stays the player's. On top of the room's ramp lighting actors
  get a key light from the camera's left (rooms are lit from the side or behind), a specular step, rim,
  darker bell interiors and E-1's patina. `ActorOutline` (hooked up by `PixelView`) renders actor depth
  before the opaques (`_ActorDepthTex`: two ramp steps darker where a nearer part overlaps) and the outline
  after them. Scenes without a voxel room get `CityLighting.ApplyFallback`. Attack warnings are red
  (`Enemy.telegraphColor`), not rose, which blended into the Line 2 and Fog Crown floors; `CityKit` keeps
  two warning reds as LUT rows 50/51 for flat actor colours (the shot's collar).
- **Behaviour** (class names are the old placeholders'; `EnemyKind` values are stored in layouts):
  `GruntEnemy` E-3 cornet swarmer: fast, weak, spawns in packs of three (`RunSceneBuilder.SwarmSize`), rears
  3 frames then a quick bell-kick jab. `FlyerEnemy` E-2 nyatiti: curved swoop (cue with dots along the curve,
  dive through the player, brake, turn). `ShooterEnemy` E-4 bassoon: inhales (tone holes light as a charge
  meter, line warning), fires one air burst (`EnemyProjectile`: pale core, red collar, outlined), recoil hop.
  `StomperEnemy` E-1 sousaphone: stomp walk, stomp attack when close (disc), and the air blast (bows to
  level its back horn, long narrow wedge) when the player stands still or it hasn't stomped for a while.
  `MechEnemy` MB-1: turret follows the player, chain punch (line + disc, long reel-in is the opening); below
  half health (phase 2) a close player sets off the walking spin (danger disc moves with it).

**Player model.** `PlayerRig` is an `ActorRig` like the enemies' (same shader, outline, shadow, 12 fps posing),
meant to read as a moving cloak more than a person: a squat bell of cloth down to the ankles with a cape flap
at the back, a bowed bell-shaped hood that opens on a dark void (no face), no arms, two short legs under the
cloak (only the boot tips show in a stride), and the keyboard slung across the front with a jade key strip.
About 1.05 m tall, a little shorter than the stand-in on the enemy concept sheet; cloth is the Twilight ramp
(`ActorMat.Cloth` / `ClothDark`), jade neon (`ActorMat.Jade`) is the player's accent. It is semi-placeholder
and expected to change. `PlayerController.UpdateRig` sets `mode` (Idle: breathing; Run: a four-frame
waddle; Dash: one low leap, refreshed at once because a dash lasts two pose frames; Down: falls forward on death), `playing` (a note is held or was within `aimHold`:
keyboard raised, key strip flickers) and the facing (the aim while playing, otherwise the way it last ran or
dashed). Hits flash the model pale and flicker it while the i-frames last; the dash leaves `ActorGhost`
afterimages (flat jade, dithered out by `ActorGhost.shader`). There is no player prefab: `SceneBuildKit.CreatePlayer`
builds the model into each scene through `EnemyPrefabBuilder.BuildModel`, with the part meshes in
`Player/Models/Player.asset` (rewritten in place, so every scene keeps its references). After changing
`PlayerRig`'s model function rebuild the scenes. A `PlayerController` without a rig falls back to a sprite.

**Run.** `RunManager` owns an ordered list of `Room`s (in `Run_Demo` index 0 is a lobby; any room without
waves is a safe zone whose exit is open, and the HUD counts only rooms with waves). A `Room` builds
its `RoomNavGrid` (0.5 m Dijkstra flow field toward the player), spawns each wave after a
telegraph, and opens its `RoomDoor` when the last wave dies. Walking through the open
door fades to the next room. `Enemy.Active` / `Enemy.Died` and `EnemyProjectile.Active`
are the global registries.

**Obstacles** are defined by convention: a non-trigger `Collider2D` with no `Rigidbody2D`
(walls, pillars, cover, locked doors). Navigation, line of sight, stomp hops and bullets
all rely on this; keep new scenery consistent with it. Their look is a separate child
(`SceneBuildKit.CreateWall` adds a lit block via `CreateBlock`, which removes the cube's 3D collider).
**Low obstacles** (water channels, the drop off a ledge) carry a `LowObstacle` component: they stop
anything that walks (and the nav grid), but notes, enemy bullets and lines of fire pass over them
(`Obstacles.BlocksShots`, `CircleCast(..., shots: true)`, `Enemy.HasLineOfFire`).

**City rooms.** A room is a `RoomLayout` asset: a voxel grid (0.5 m cells; cell z = 0 sits on the
ground, a voxel is a block id + vine level), free-form *detail boxes* for thin things and far
scenery (signs, awnings, the city below), prop sprites, point lights, wires, enemy spawns per wave
(one spawn = one enemy; the importer writes cornet swarmers as packs of three spawns),
the player start, the exit and a `TierLook` (ramp, sun, ambient, fog, sky, motes). Layout space is
metres from the room origin with **z up**; `VoxelRoom` maps it to the world (height = −Z).
- `VoxelRoom` (`[ExecuteAlways]`, runs before everything else) builds the room when enabled: chunk
  meshes (`VoxelMesher`; only the faces the fixed camera sees: top, +X, −Y), detail boxes, upright
  prop quads, wires, light glows and motes (overlay layer). In play mode it also builds the gameplay
  side and hands it to the `Room` on the same object via `Room.Configure`: obstacle colliders, pit
  colliders (`LowObstacle`), the exit gate (`RoomDoor`), the entry and the waves. Nothing built is
  saved in the scene, so **editing a layout needs no scene rebuild**.
- What a column means comes from `RoomMap`: anything solid in the first 2 m above the ground is an
  *obstacle*; solid just below the ground with headroom is *floor*; otherwise it is a *pit*
  (walking blocked, shots pass). Geometry 2 m up and higher (awnings, viaducts, roofs) never
  collides. A lookbook room's walkable ground is at height 0; raised walkable ground is the
  generated city's (its `WalkMap` and `Ground`, below).
- Look: textures hold **palette indices** (the kit builds the tile atlas, the ramp LUT and sprite
  textures from its data at load). `CityRamp.hlsl` does the lookbook's lighting: ambient × baked
  voxel occlusion + sun × shadow map + the room's point lights → brightness → steps along the
  texel's palette ramp with a Bayer dither (anchored to the world so it doesn't crawl), light
  colour only tints; height/depth fog is dithered in four levels; emissive palette entries skip
  both. Vines and the flood line are drawn by the shader. All tier values are shader globals set
  by `CityLighting.Apply` for the **one active room** (`VoxelRoom.Active`, switched on `Room.Entered`),
  which also aims the scene's directional light so the shadow map matches the tier's sun.
- Everything in the kit and the eight lookbook rooms comes from the lookbook mock:
  `node tools/city_mock/export.js` turns `docs/art-direction/mock/lookbook-engine.js` (the lookbook's
  own code) into `Assets/Editor/City/MockData/city_mock.json`, and *SynthGame > City > Import Lookbook
  Mock* (`CityMockImporter`) turns that into `CityKit.asset` and `City/Rooms/*.asset`, voxelising
  boxes, and placing starts, exits and waves on floor reachable from the start. Re-importing rooms
  **overwrites edits to those eight layouts** (the menu asks first); block ids are append-only.
- **Room Editor** (*SynthGame > City > Room Editor*, `RoomEditorWindow`): pick or create a layout and
  edit it in the Scene view on a live preview (not part of the open scene). Modes: Voxels (add /
  erase / paint / box / vines / pick, block palette, brush size, work plane), Props, Lights, Spawns
  (enemy kind + wave), Markers (player start, exit), Room (name, tier preset, look, detail boxes,
  validation, add to the run). *Playtest* builds `Room_Playtest.unity` with just that room and
  enters play mode. Undo works; edits are saved in the layout asset.

**Generated city (the climb).** The launch menu's *City run* plays a generated **stretch**: one continuous walk
up a hillside of rooms (plazas, terraces, courts, streets, markets, water courts, rooftops, ledge climbs, stair
fights, bridges, indoor rooms, specials, a finale) joined by connectors (stairs, landings, ramps, level walks,
doors into buildings, alleys between them), each placed behind and usually above the last. It is a C# port of
the Room Kit mock (`tools/room_kit/gen.js`, its design notes in `tools/room_kit/decisions.md`).
- **Generator space** is the mock's: x, y on the floor, z up, the camera looking from +x +y (back edges x0 / y0
  are the top of the screen). The world is `(x, -y)` with height −Z (`GenSpace`). `StretchGenerator.Generate(settings,
  catalog, seed)` is deterministic per seed: it plans the chain of room types (flows: breathing, fork and rejoin,
  terrace spine, crescendo; indoor runs of 2–3 close rooms; specials), places each room behind the previous one
  with no overlaps, adds an arrival landing in front of the first room and indoor side rooms behind doors, builds
  every room (`BuildRoom`: one method per type), connector and the city backdrop as boxes / sprites / lights /
  wires, and buys each fight's enemies from a budget (class, size, the type's `spawnScale`), split into waves.
  Nothing in front of a room may hide it: walls and buildings are capped by what stands behind them on screen
  (`CapFor`, the camera's 0.53 m of floor per metre of height). `WalkMap` then records every 0.25 m cell's floor
  height, owner (room index, or 1000 + connector) and kind (floor; low = feet stop, shots pass: ledges higher
  than 0.72 m, channels, the drop off an edge; tall = walls).
- **Room types are data**: `RoomCatalog` (`Resources/SynthGame/RoomCatalog.asset`; `RoomCatalog.Default` falls back
  to built-in defaults) lists areas (materials, planting, kits, default time and weather) and room types (class,
  sizes, weight, areas, flags, enemy budget, **authored variants**). A new type without a builder is built as a plaza
  (or an indoor shell). *SynthGame > City > Room Generator* edits the catalog, previews one type between two
  landings or a whole stretch in the Scene view, and **bakes** the previewed room into a `RoomLayout`
  (`City/Variants/<type>/`, `RoomVariantBaker`) that opens in the Room Editor: spawns, cover, props and lights are
  edited there, and the generator uses the variant for that type (`variantChance`), mirrored for rooms on the y
  axis, with the generator keeping the shell (edges, openings, an indoor type's building) and clearing the way to
  every opening. *Create or Update Room Catalog* (or `RoomGeneratorWindow.CreateCatalogFromCommandLine`) writes the
  asset and adds any new default type.
- **In the scene**: `RunManager.StartGenerated(settings)` builds a `StretchWorld` at `generatedOrigin` (well away from
  the scene's rooms) and swaps the run onto its rooms; R restarts the same seed, the pause menu makes a new one.
  The world registers its `WalkMap` with `Ground`, builds `StretchMesher` meshes (grouped by 24 m chunk and by
  openable shape), sprite quads, lamps (the 32 nearest are lit, `CityLighting` holds 32), colliders from the walk
  map, a `Room` per fight and a `Veil` per opening. Walking ≥ 0.9 m into a fight's room starts it and raises its
  veils (`StretchSettings.veils`: all openings, exit only, off); clearing lowers them; clearing the finale
  completes the run. The building you are in (and an alley's camera-side block, or any shape hiding you)
  dissolves through `_Dissolve` (CityBlock, per renderer) while the world outside it darkens
  (`_CityInteriorRect/Params` in `CityRamp.hlsl`). Fog is measured from `_CityFogOrigin`: the room you are in
  (its middle and floor), eased to the next room as you move on; it must never follow the player per frame or
  its dithered levels crawl over the floors. `_CityOrigin` (vines, flood line) stays at the stretch's origin.
  Stacked floor layers (paths, mosaics, edge strips, contact shade) sit at least 4 mm apart: the stretch is built
  ~1.6 km from the scene origin, where floats can't separate millimetres and close layers z-fight.
- **Walkable height** everywhere: `Ground.HeightAt` (0 unless a level registers a provider). Actors keep their
  root at z = 0 (an interpolated `Rigidbody2D` must never be moved in Z) and `StandOnGround` lifts their children
  to the floor only while the frame renders. `View.Lift`, shots (they ease down off a terrace), telegraphs, rings,
  pools, damage numbers, debris and afterimages sit on the floor; the camera follows the player's height and the
  mouse aims on the player's plane (`View.GroundPoint(camera, screen, height)`). The player shows as a jade checker
  where the world hides it (`ActorOutline`'s third pass, `ActorHidden.shader`).
- **Noclip** (dev panel: `PlayerController.Noclip`, speed x1/x2/x4): the player's hitbox becomes a trigger (walls,
  ledges, veils and the world's edge don't stop it), it takes no damage and walking into a room starts no fight.
  Its drawn height comes from `Ground.SurfaceAt` (`StandOnGround.HeightSource`): the walk map's floor where there
  is one, elsewhere gravity over the stretch's box tops (`StretchWorld.SurfaceAt`: the highest top no more than a
  step above the current height, so it drops off ledges and stays at street level inside buildings). Turning it
  off puts the player on the nearest walkable floor (`StretchWorld.NearestWalkable`, else clear of obstacles).
- **Look**: the Room Kit's **Soft Stone** palette, tiles (`rk/…`) and sprites (trees / bushes as
  `rk/tree|bush/<style>/<size>/<k>`) live in the `CityKit` beside the lookbook's (`RoomKitImporter`:
  `node tools/room_kit/export.js`, then *SynthGame > City > Import Room Kit (Soft Stone)*; a lookbook re-import
  keeps them). `TierLook.palette` picks the LUT (`CityKit.LutFor`); `CityKit.ComposeLook(palette, time, weather)`
  builds a look from the Room Kit's times (morning, overcast, dusk, night) and weathers (clear, mist, rain, wind,
  snow). Facades pick wall / window / lit window per 2 m cell; *shops* boxes get a shopfront band at street level
  whose doors are **boarded up**, and every boarded door on walkable ground gets rubble or planks in front, so the
  only doors that read as open are real ones (lit frames, a red veil while the room fights).
- **Atmosphere** (one per scene) owns time and weather: the area's defaults unless one is picked (pause menu, the
  settings panel, T / Y). In the lookbook rooms a picked time relights the room in its own palette. In the generated
  city street lamps burn by the time (`TimeOfDay.lamps`; every lamp has its light, `GenLight.lamp`) and the share of
  lit windows follows it (`StretchMesher.LitScale`; a time change rebuilds the meshes).
- `tools/unity.sh screenshot Assets/Scenes/City_Demo.unity out.png 960x540 -symphonyStretch seed:area:flow:open:time:weather
  -symphonyRoom N` renders a generated room headlessly (edit mode: no enemies or veils).

**HUD look (Faceplate).** All IMGUI HUDs (`RackHUD`, `RunHUD`, `PauseMenu`, `DemoHUD`) draw through `Faceplate`: panels are
synth hardware (graded Twilight plate, brass rim, corner screws), numbers sit on green LCD inserts, state is LEDs, devices in
the rack are joined by patch cables, knobs are brass with a jade needle (pale blue when an LFO moves them). Colours are palette
entries only (`Faceplate.Tw0`..., jade = player, rose = enemies); labels use Chakra Petch, readouts Share Tech Mono. Lay out
in the 1600x900 reference space (`Faceplate.GuiScale`). The run HUD shows health (LED ladder), dash LEDs and the wave strip;
it deliberately shows no room number or room name. Damage numbers and enemy health bars use the same palette.

**Pixel view.** `PixelView` (on the main camera) renders the world into a point-sampled target
270 px tall (`Z` toggles the 180 px close view) at 22.63 px per metre, the lookbook's scale, and a
second camera upscales it to the screen (`PixelPresent.shader`, sharp-bilinear). The world camera is
snapped to whole pixels and the remainder is applied in the upscale, so scrolling is smooth and
texels don't shimmer. Objects on the **overlay layer** (`PixelView.OverlayLayer`, the built-in
TransparentFX layer) are drawn by a stacked camera at full screen resolution on top, without depth
against the world: note traces, wave rings, damage numbers, labels, light glows, motes. Actor models
get their outline from two extra passes on the world camera (`ActorOutline`). Bloom and a
vignette run on the upscaled image. IMGUI HUDs are unaffected. Mouse aim goes through
`View.GroundPoint`, which converts via `PixelView.ScreenRay`; don't use the camera's own
`ScreenPointToRay` (its pixels aren't screen pixels).
- **Depth lean** (pause menu: Off / Subtle (default) / Strong, `GameSettings.Depth`; strengths are `PixelView`'s
  `subtleLean` / `strongLean`). The orthographic view has no parallax, so the city fakes a little perspective:
  every vertex is pushed along the screen's right axis, away from the view's centre, by
  strength × (height above the floor the camera follows, `FollowCamera.FocusHeight`) × (metres from the
  centre). Tall facades lean outward as they pass, drops pull inward, and the floor you stand on never
  moves. Only clip positions move (`CityLean`/`CityLeanClip` in `CityLean.hlsl`, in the camera passes of
  `CityBlock`, `CitySprite`, `CityActor`, `ActorGhost`, `ActorHidden` and `LeanSprite`); lighting, fog and
  shadow casting keep true positions, and `CityBayer` dithers at the leaned position so the pattern stays
  on the pixel grid. Anything drawn with Sprites/Default (decals, telegraphs, health bars, glows) doesn't
  lean: fine near the followed floor, so scenery hung high on buildings uses `RuntimeArt.SceneryMaterial`
  (`LeanSprite`) instead. `View.GroundPoint` takes the aim back through `DepthLean.Remove`, and the world
  camera culls a little wider while it is on. Edit mode and headless runs draw without it. Continuous, not
  pixel-stepped: tall facades can show a faint stair-step crawl as they lean.

**View (2.5D).** Gameplay never leaves the XY plane (z = 0); **height is −Z** (`View.Up`). Raised floors (the
generated city) are drawn, never simulated: see *Walkable height* above.
The camera (`FollowCamera`) is orthographic, yawed `View.Yaw` (45°, so walls along the world axes run
along the screen diagonals; it looks toward −X +Y) and pitched `View.Pitch` (36.87°: depth draws at
0.6, height at 0.8). It never turns, so standing things use a fixed rotation, not a per-frame billboard.
Screen right is the ground direction `View.ScreenRight2D` (+X +Y), screen up is `View.ScreenUp2D`:
- WASD and the dash are screen-relative (`View.InputToGround`). Anything that draws a ground
  direction inside an upright frame (sprite flips, weapon pivots, eyes) converts it with
  `View.ScreenX` / `View.GroundToScreen`; never read `direction.x` as "right".
- Enemies are 3D models: a `Model` child with `View.ModelRotation` (models are y-up, z-forward), turned
  about its own y to face a ground direction by `ActorRig`. They write depth, so sprites sort against
  them per pixel. The blob shadow is gone; models cast real ones.
- The player is a model too (`PlayerRig`). Sprite actors (the dummies) put their sprites under an upright frame
  (`View.CreateUprightFrame(root, lift)`): a vertical plane stretched by `1/cos(pitch)` so it
  looks like a flat sprite on screen without leaning into walls, with a `SortingGroup` at
  `View.ActorOrder` so actors depth-sort against each other. Inside the frame, local y is
  screen height, so squash, hop and hover code works in local XY as before. Enemy health bars sit in
  an upright frame of their own above the model.
- Ground decals (telegraphs, range rings, shadows, pools, floor text) stay flat at z = 0 with
  their low `sortingOrder`s; floors' top faces sit at z = +0.02 to avoid z-fighting (voxel rooms
  are lowered by the same amount). Lines use `LineAlignment.TransformZ` so they lie flat. Floor text
  is turned by `View.GroundRotation` so it reads along the screen.
- Projectiles and burst fx are lifted (`View.Lift`, `View.ShotHeight`) and stood up with
  `View.Stand`; their sweeps stay 2D. Damage numbers rise along `View.ScreenUp`.
- Mouse aim uses `View.GroundPoint(camera, mouse)` (ray vs ground plane), never `ScreenToWorldPoint`.
- 3D models are authored Y-up: parent them under a transform with `View.ModelRotation`.
- Sprites, lines and TMP use unlit shaders (`Sprites/Default`); scenery uses URP Simple Lit
  materials created as assets by `SceneBuildKit.LitMaterial`. The builders add one directional
  key light and flat ambient (`SceneBuildKit.CreateLighting`).

## Scenes are generated from code

| Scene | Builder (menu `SynthGame/…`) |
|---|---|
| `Assets/Scenes/ADSR_Demo.unity` – practice arena, dummies | `ADSRDemoSceneBuilder` – *Build ADSR Demo Scene* |
| `Assets/Scenes/Run_Demo.unity` – lobby + 7 rooms; also regenerates enemy prefabs | `RunSceneBuilder` – *Build Run Demo Scene (7 rooms)* |
| `Assets/Game/Enemies/Prefabs/*.prefab` + `Enemies/Models/*.asset` (part meshes, `Actor.mat`) | `EnemyPrefabBuilder` – *Build Enemy Prefabs* |
| `Assets/Game/Player/Models/Player.asset` (the player's part meshes) | written by every scene builder (`SceneBuildKit.CreatePlayer`) |
| `Assets/Scenes/City_Demo.unity` – a run through the city rooms listed in `CityKit.runRooms` (the eight lookbook areas, river to summit: The Silt, The Drowned Bandstand, Stilt Row (safe zone), Hotpot Stairs, Lantern Terrace Market, Line 2, Dawn Concourse, Fog Crown). Opens on a launch menu (`LaunchMenu`, M reopens it; skipped in batchmode, which starts the lookbook run): the generated city run (cog: its settings; built at runtime, so nothing about it is in the scene but the `Atmosphere` object), the lookbook run, or a training room outside it (`RunManager.trainingRoom`: open walled floor with dummies, layout `City/Rooms/Training.asset` rewritten by the builder from Dawn Concourse's look) | `CitySceneBuilder` – *City > Build City Demo Scene* |
| `Assets/Scenes/Room_Playtest.unity` – one room, written by the Room Editor's *Playtest* | `CitySceneBuilder.BuildPlaytest` |

- Change the builder, then rebuild. Hand edits to these scenes/prefabs are overwritten.
- City scenes only hold a `Room` + `VoxelRoom` per layout: change rooms by editing their `RoomLayout`
  (Room Editor), and rebuild `City_Demo` only when the room list changes. The city builder needs the
  enemy prefabs (build `Run_Demo` first) and the imported kit.
- Shared construction helpers (player rig incl. `RackAudio`, the `Music` object (`CreateMusic` from the `MusicTracks` table at the top), camera + light, help + rack HUDs + pause menu, dummies,
  walls/blocks/floors, lit materials, labels, `SetField` for serialized private fields) are in
  `Assets/Editor/SceneBuildKit.cs`.
- Render pipeline: `RenderSetup` (menu *Apply Render Setup (URP)*, or
  `tools/unity.sh method RenderSetup.ApplyFromCommandLine`) creates the URP assets in
  `Assets/Game/Data/Rendering/` and assigns them in Graphics settings. Change rendering settings there.
- `Run_Demo` room layouts and waves are data at the top of `RunSceneBuilder.cs`; enemy stats (HP, mass,
  radius, speed) are the table in `EnemyPrefabBuilder.BuildAll`, attack numbers are the serialized
  defaults in each enemy class.
- Batchmode: `-executeMethod RunSceneBuilder.BuildFromCommandLine -quit` (same for `ADSRDemoSceneBuilder`).
- Rebuild headlessly with `tools/unity.sh method RunSceneBuilder.BuildFromCommandLine` (or
  `ADSRDemoSceneBuilder.BuildFromCommandLine`, `EnemyPrefabBuilder.BuildFromCommandLine`,
  `CitySceneBuilder.BuildFromCommandLine`, `CityMockImporter.ImportFromCommandLine`, or
  `CityMockImporter.ImportKitFromCommandLine` for the kit without touching the rooms) and commit the
  regenerated scene/prefab/asset diff.
- New `.cs`/asset files need a `.meta`; let Unity create it (`tools/unity.sh compile` does), or,
  when working by hand next to the open editor, pre-generate one with a fixed GUID so generated
  scenes keep valid references.

## Controls (demo scenes)

WASD move (screen-relative) · LMB play note (press/hold/release) · RMB Special (mod slot) · Space/LShift dash ·
Z zoom the pixel view in/out · Tab expand/collapse rack · F1 dev panel (noclip, no damage, Hide HUD, the Signal Stages switch) · F2 hide / show the whole HUD · H toggle help · Esc pause / settings (music + synth volume, time + weather, depth lean) · rack: drag knobs (scroll steps,
shift = fine), drag modules by their header, right-click stash/equip, shift+right-click
discards from inventory · Run: R restart after death/finish, K kill room's enemies (debug) · City demo: M launch menu (city run + settings / lookbook rooms / training room), T / Y cycle time of day / weather ·
ADSR demo: R reset dummies.

## Testing

Use the headless wrapper (Unity 2022.3.20f1 at `/Applications/Unity/Unity.app` is found
automatically). It prints a short summary and the path of the full log:

| Command | Use |
|---|---|
| `tools/unity.sh compile` | After every code change. Imports new assets, generates `.meta` files, prints compiler errors |
| `tools/unity.sh test editmode [filter]` | Model tests (fast). Filter by namespace/class/test name |
| `tools/unity.sh test playmode [filter]` | Weapon, scene smoke tests, enemies, run playthrough |
| `tools/unity.sh screenshot Assets/Scenes/X.unity out.png [WxH] [-symphonyRoom N] [-symphonyOffset x,y] [-symphonyZoom 1] [-symphonyEnemies list] [-symphonyStretch seed:area:flow[:open]]` | Render a scene's main camera to PNG (for PRs); with a `PixelView` the composed pixel frame. `-symphonyRoom N` frames the Nth city room (0-based). `-symphonyStretch 4:low:breathing` builds a generated stretch (use `City_Demo.unity`) and frames its room N; `:open` = an indoor room's index or an alley's 1000 + connector, shown cut away. `-symphonyEnemies "Grunt:-3:0,Stomper:2:0:90:2,Player:0:-1"` stands enemy prefabs at rest round the framed point (name : metres right : metres up on screen [: degrees turned [: damage stage]]); `Player` moves and turns the scene's player instead |
| `tools/unity.sh method Class.Method [-arg value ...]` | Run an editor method, e.g. a scene builder |
| `tools/unity.sh build [StandaloneOSX]` | Full player build |
| `tools/unity.sh log` | Path of the most recent full log (grep it; don't read it whole) |

- Runs take minutes and queue for a host-wide Unity slot. That's normal; don't kill them.
- Unity refuses to open a project that is already open in the editor. If it is, rsync the
  project (including `Library/`) to a scratch directory, test there, copy verified files back.
  (Symphony agents work in their own worktrees, so this doesn't affect them.)
- Runs that load scenes with Wwise live sometimes **segfault (exit 139) during shutdown,
  after results are written**. `tools/unity.sh test` then uses the results file as the verdict
  (it prints a note); if you run Unity directly, judge by the results XML, not the exit code.
- EditMode covers the model (tone, envelope runner, effects + order + LFOs, the Signal Stages rules (`SignalStageTests`), rack/inventory/knob
  windows, patch stats incl. the shape DPS-parity check, trace style, MIDI parsing + melody sequencer), the view convention, the
  depth lean (`DepthLeanTests`), the city (palette ramps + LUT, voxel grid, room map, mesher, every lookbook room's start / exit / spawns,
  the Room Editor's edit operations, the Room Kit import, the Wwise pitch curves (`WwiseTuningTests`)), the generator (`StretchGeneratorTests`: deterministic per
  seed, every flow / area / climb generates, every room and connector reachable on foot over many seeds, spawns on
  free floor, disabled types never appear; `RoomVariantTests`: a baked room comes back as a variant), and the enemy models (`ActorModelTests`: mesh winding, palette, every
  prefab posing all its parts at every damage stage, agreed sizes, what the stages take off, pose curves; the
  player model's size, parts per pose and run cycle).
  PlayMode covers weapon behaviour (classic and under the stage rules: `SignalStageWeaponTests`), notes following the melody (`MelodyWeaponTests`, conductor on a hand-set clock), the ADSR scene smoke test (incl. the player model posing for dash, playing and death),
  player dash / enemy behaviour (each enemy's attack, the air blast, swoop curve, mech punch and phase-2
  spin, damage stages and debris, hit flash), a god-mode playthrough of all rooms of both runs, water blocking
  feet but not shots, and the generated city (`GeneratedCityTests`: the stretch builds, the player stands on its
  floors, walking in raises a room's veils and starts its waves, a raised veil stops feet and shots, clearing the
  finale completes the run, noclip passes walls, starts no fights, settles on surfaces and lands back on floor,
  Hide HUD drops damage numbers and the range ring; it leaves an empty scene behind for the tests after it).
  PlayMode tests that load generated scenes or prefabs fail if they haven't been built.
- To look at the game headlessly, use `tools/unity.sh screenshot` (it renders with graphics).
  Don't commit ad-hoc capture scripts. Screenshots show edit-mode state: city rooms have their
  geometry, props and lights, but no door, colliders or enemies (those are built in play mode).
- `PixelView` turns itself off when there is no graphics device (`-nographics` test runs): Unity's
  null device crashes drawing lines into an offscreen target. Tests then see the plain camera.
- Screenshots show enemies only with `-symphonyEnemies` (rest pose). To see attacks, capture play-mode
  frames with a temporary PlayMode test calling `PixelView.Capture` under `SYMPHONY_UNITY_GRAPHICS=1`.

## Wwise

- Rack objects (busses `FX_Slot1..3`, RTPCs `FX_S{slot}_K{knob}` 0–100, ShareSets
  `FX_{Effect}_S{slot}`, Delay as `FX_Delay{Short,Mid,Long}_S{slot}` because Wwise Delay's time
  can't take an RTPC) are created by `tools/wwise_rack_setup.py` over WAAPI. Change its tables,
  run it against a `WwiseConsole.sh waapi-server` (Authoring closed), then regenerate banks.
  Its per-effect knob order must match `ModuleDef.Defaults()`.
- **Pitch**: `*_FreqRTCP` is the note in Hz (game parameters 20–8000; values outside are clamped) bound to each Synth
  One's Base Frequency through a **linear, 1:1** RTPC curve (Curve `Flags` 1). Wwise gives frequency properties
  log-scaled curves by default (`Flags` 5), which bend every pitch between the endpoints even when they match
  (440 Hz came out at ~171 Hz, octaves stretched; the projectile's curve also topped out at 58.5 Hz, so fired
  notes droned at ~53 Hz). Keep them linear; `WwiseTuningTests` reads the work units to check.
- RTPC families `Synth_*` (held voice), `Projectile_*`, `Impact_*`; e.g. `_FreqRTCP`,
  `_Osc1/2_Waveform`, `_Osc1/2_Fine` (cents + 7200), `_Osc1/2_PWM`, `_VolumeRTCP` (0–100).
  Volume RTPCs default to 50 in Wwise, so always set them before posting.
- Music: not in the Wwise project yet (tracks play as Unity clips). A track needs a Music Segment (entry cue at the bar the `.mid`
  starts on) in a looping playlist, `Music_Play` / `Music_Stop` events and a bus outside `FX_Slot1..3`; then set the event
  names in `SceneBuildKit.MusicTracks` (a Wwise event takes precedence over the clip).
- Don't put Wwise Envelope modulators on the weapon voice's volume; the C# envelope is the
  envelope (one on `Shoot_Synth` was removed because it silenced held notes).
- `Impact_Synth`'s voice never ends on its own; `SynthAudio.PlayImpact` stops it explicitly.
- `Kick_Impact` is excluded from the banks (Inclusion = False).
- Edit `.wwu` files only with Wwise Authoring closed. Regenerate banks with:
  `"/Applications/Audiokinetic/Wwise 2023.1.4.8496/Wwise.app/Contents/Tools/WwiseConsole.sh" generate-soundbank "$PWD/WwiseSynthTest_WwiseProject/WwiseSynthTest_WwiseProject.wproj" --platform Mac Windows`
  (an **absolute** `.wproj` path: with a relative one the console, running under Wine, can't find `Originals/` and
  writes a bank without the Icicle sound, reporting `MissingOriginalFile`)
  and commit the regenerated `GeneratedSoundBanks/`.

## Conventions

- New code: braces on the same line, `[SerializeField]` private fields (no `private`
  keyword), a short `//` header comment on each class saying what it is and why, sparse
  inline comments. Match the legacy style only when editing legacy files.
- Balance numbers go in `SynthTuning` (weapon), `EnemyPrefabBuilder` and the enemy classes' serialized
  defaults (enemies), `RunSceneBuilder` (`Run_Demo` rooms) or the room layouts (city spawns; the lookbook rooms' waves are the table at the top of `CityMockImporter`),
  not scattered constants. After changing `EnvelopeShapeDef.Defaults()` or `ModuleDef.Defaults()`,
  run `tools/unity.sh method SynthTuningDefaults.ApplyFromCommandLine` (the asset keeps saved arrays). Enemy HP is balanced against ~45 DPS per default weapon
  (flyer 40, shooter 60, a cornet pack 3 × 34, stomper 260, mech 700).
- Keep the `Model/` layer free of MonoBehaviours and Wwise so it stays EditMode-testable.
- Add or update tests with behaviour changes.

## Unattended agents (Symphony)

Issues on the project board are worked by unattended Claude sessions, each in its own git
worktree on the issue branch (`$SYMPHONY_ISSUE_BRANCH` is set). In those sessions:

- **Never hand-edit Unity-serialized files**: `.unity`, `.prefab`, `.asset` (including
  `SynthTuning.asset`), `.mat`, `.anim`, `.controller`, `ProjectSettings/**` and every `.meta`.
  Edits are blocked by policy, and hand edits break GUID references silently.
  - Scenes and enemy prefabs: change the builder, then run it with `tools/unity.sh method`.
  - Other assets (e.g. balance values in `SynthTuning.asset`): write an editor method under
    `Assets/Editor/` that loads the asset, sets the fields, calls `EditorUtility.SetDirty` and
    `AssetDatabase.SaveAssets`, run it with `tools/unity.sh method`, and commit both. See
    `Assets/Editor/Symphony/SymphonyCI.cs` for the pattern.
  - New files: create the script, run `tools/unity.sh compile`, commit the file **and** its new
    `.meta`. Rename/move with `git mv` on the file and its `.meta` together; never recreate a `.meta`.
  - Merge conflicts in scenes/prefabs: regenerate them with the builder rather than merging YAML.
- Verify with the `unity-verify` skill before opening a PR: compile clean, EditMode passing, and
  PlayMode for anything touching runtime behaviour. Attach screenshots for visual changes.
- Small, focused commits on the issue branch; never commit to `main`. Push with
  `git push -u origin HEAD`; open and merge PRs only through the `mcp__tracker__*` tools.
