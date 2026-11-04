# SynthGame

Hades-style top-down roguelite where the weapon is a synthesizer. Gameplay (C#) and
sound (Wwise Synth One voices driven by RTPCs) are built from the same patch data, so
what you hear is what the weapon does.

- Unity **2022.3.20f1**, 2D physics, old Input Manager (`Input.GetKey`), IMGUI for HUDs
- Wwise **2023.1** integration; Wwise project in `WwiseSynthTest_WwiseProject/`, soundbank `Main`
- Placeholder art only: sprites are generated circles/squares (`RuntimeArt`, `Assets/Game/Demo/Art`)

> **Keep this file current.** When you add a system, folder, scene, Wwise event/RTPC,
> test suite or workflow step, or change how an existing piece works, update the
> matching section here in the same change. Remove anything that is no longer true.

## Layout

New code lives in `Assets/Game/` under the **`SynthGame` asmdef** (references
`AK.Wwise.Unity.API`, `Unity.TextMeshPro`). Editor-only builders are in `Assets/Editor/`.

| Folder | What's there |
|---|---|
| `SynthWeapon/Model/` | Pure C#, no scene dependencies, unit-tested. `SynthPatch` (the build: notched waveform, envelope shape + stage notches, detune, pulse width, signal-chain slots, mod slot), `EnvelopeShape` (Pluck / Pad / Swell), `EnvelopeRunner` (ADSR state machine → hit events), `ToneModel` (harshness H from waveform + detune), `SignalChain` (Delay, Distortion; slot order matters), `PatchStats` (everything derived from a patch), `DpsEstimator`, `SynthTuning` (ScriptableObject holding every balance number) |
| `SynthWeapon/Runtime/` | MonoBehaviours. `EnvelopeWeapon` (runs the envelope, fires `NoteProjectile`s), `SynthVoice` (the held note's Wwise voice), `SynthAudio` (all Wwise calls), `SynthPlayerInput` (mouse → weapon), `PatchBayStation` (trigger zone where the patch may be edited) |
| `Combat/` | `Health`, `Damageable` (`TakeHit(DamageInfo)` returns false when `Invulnerable`), `DamageInfo`, `DamageNumbers`, `TrainingDummy` |
| `Player/` | `PlayerController` (WASD, 8-way dash with i-frames, hurt/death), `FollowCamera` (follow + `Shake`) |
| `Enemies/` | `Enemy` base (spawn-in, hit flash, health bar, separation, pathing helpers, telegraph tracking) and `FlyerEnemy`, `StomperEnemy`, `GruntEnemy`, `ShooterEnemy`, `EnemyProjectile`. Prefabs in `Enemies/Prefabs/` are **generated** |
| `Rooms/` | `RunManager` (linear run: lobby → rooms, fades, heal on clear, restart), `Room` (waves, spawn markers, door), `RoomDoor`, `RoomNavGrid` (+ static `Obstacles`), `RunHUD` |
| `Common/` | `RuntimeArt`, `Fx` (bursts, rings, afterimages), `Telegraph` (disc / wedge / line attack warnings) |
| `Demo/` | `DemoHUD` (envelope + tone panels, patch bay window, HUD toggle), `RangeIndicator` |
| `Data/` | `SynthTuning.asset`, `NoFriction.physicsMaterial2D` |
| `Tests/EditMode`, `Tests/PlayMode` | NUnit suites in their own asmdefs |

**Legacy prototype** (Assembly-CSharp): `Assets/Synth.cs`, `soundTest.cs`, `PlayerMovement.cs`,
`CameraFollow.cs`, `Projectile/`, `CompScripts/`, `UI_Elements/`, `DEPRECATED_SCRIPTS/`.
Used only by `Assets/Scenes/SampleScene.unity`. Leave it working; don't build new features on it.

## How the pieces fit

**Weapon.** `SynthPlayerInput` sets `EnvelopeWeapon.Gate` (LMB held), `SpecialHeld` (RMB)
and `AimDirection` each frame. `EnvelopeWeapon` ticks an `EnvelopeRunner`; its events
(burst, sustain ticks, release shot…) become `HitSpec`s, which `SignalChain` reshapes
(Delay adds echoes, Distortion soft-clips). Each hit spawns a `NoteProjectile` that
sweeps a circle cast and calls `Damageable.TakeHit`.

Damage = envelope stage base × level → signal chain → ×(1 + `harshDamageBonus`·H) →
crit roll (pure tones crit more) → cut off at the tone's range (harsh = shorter).
All coefficients come from `SynthTuning`; `SynthTuning.Fallback` is used when no asset is assigned.

**Patch editing** only happens while standing in a `PatchBayStation` (E opens the
window in `DemoHUD`). Gameplay parameters are notched; `EnvelopeWeapon` rebuilds
`PatchStats` and raises `PatchChanged` when the patch changes.

**Audio.** C# owns the envelope clock: `SynthVoice` posts `Synth_Play` once and then
drives `Synth_VolumeRTCP` every frame from the runner's level, so sound and damage can't
drift. `SynthAudio` sets every RTPC **on a specific game object** (never global) so the
held voice, flying note voices (`Projectile_Play/Stop`) and impacts (`Impact_Play`) can
carry different patches. `SynthAudio.Muted = true` lets tests run without Wwise.

**Run.** `RunManager` owns an ordered list of `Room`s (index 0 = lobby). A `Room` builds
its `RoomNavGrid` (0.5 m Dijkstra flow field toward the player), spawns each wave after a
telegraph, and opens its `RoomDoor` when the last wave dies. Walking through the open
door fades to the next room. `Enemy.Active` / `Enemy.Died` and `EnemyProjectile.Active`
are the global registries.

**Obstacles** are defined by convention: a non-trigger `Collider2D` with no `Rigidbody2D`
(walls, pillars, cover, locked doors). Navigation, line of sight, stomp hops and bullets
all rely on this; keep new scenery consistent with it.

## Scenes are generated from code

| Scene | Builder (menu `SynthGame/…`) |
|---|---|
| `Assets/Scenes/ADSR_Demo.unity` – practice arena, dummies, patch bay | `ADSRDemoSceneBuilder` – *Build ADSR Demo Scene* |
| `Assets/Scenes/Run_Demo.unity` – lobby + 7 rooms; also regenerates enemy prefabs | `RunSceneBuilder` – *Build Run Demo Scene (7 rooms)* |

- Change the builder, then rebuild. Hand edits to these scenes/prefabs are overwritten.
- Shared construction helpers (player rig, camera, HUD, patch bay, dummies, walls, labels,
  `SetField` for serialized private fields) are in `Assets/Editor/SceneBuildKit.cs`.
- Room layouts, waves and enemy stats (HP, mass, radius) are data at the top of `RunSceneBuilder.cs`.
- Batchmode: `-executeMethod RunSceneBuilder.BuildFromCommandLine -quit` (same for `ADSRDemoSceneBuilder`).
- Rebuild headlessly with `tools/unity.sh method RunSceneBuilder.BuildFromCommandLine` (or
  `ADSRDemoSceneBuilder.BuildFromCommandLine`) and commit the regenerated scene/prefab diff.
- New `.cs`/asset files need a `.meta`; let Unity create it (`tools/unity.sh compile` does), or,
  when working by hand next to the open editor, pre-generate one with a fixed GUID so generated
  scenes keep valid references.

## Controls (demo scenes)

WASD move · LMB play note (press/hold/release) · RMB Special (mod slot) · Space/LShift dash ·
E patch bay · H toggle HUD · Run: R restart after death/finish, K kill room's enemies (debug) ·
ADSR demo: R reset dummies.

## Testing

Use the headless wrapper (Unity 2022.3.20f1 at `/Applications/Unity/Unity.app` is found
automatically). It prints a short summary and the path of the full log:

| Command | Use |
|---|---|
| `tools/unity.sh compile` | After every code change. Imports new assets, generates `.meta` files, prints compiler errors |
| `tools/unity.sh test editmode [filter]` | Model tests (fast). Filter by namespace/class/test name |
| `tools/unity.sh test playmode [filter]` | Weapon, scene smoke tests, enemies, run playthrough |
| `tools/unity.sh screenshot Assets/Scenes/X.unity out.png [WxH]` | Render a scene's main camera to PNG (for PRs) |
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
- EditMode covers the model (tone, envelope runner, signal chain, patch stats incl. the
  shape DPS-parity check). PlayMode covers weapon behaviour, the ADSR scene smoke test,
  player dash / enemy behaviour, and a god-mode playthrough of all rooms.
  PlayMode tests that load generated scenes or prefabs fail if they haven't been built.
- To look at the game headlessly, use `tools/unity.sh screenshot` (it renders with graphics).
  Don't commit ad-hoc capture scripts.

## Wwise

- RTPC families `Synth_*` (held voice), `Projectile_*`, `Impact_*`; e.g. `_FreqRTCP`,
  `_Osc1/2_Waveform`, `_Osc1/2_Fine` (cents + 7200), `_Osc1/2_PWM`, `_VolumeRTCP` (0–100).
  Volume RTPCs default to 50 in Wwise, so always set them before posting.
- Don't put Wwise Envelope modulators on the weapon voice's volume; the C# envelope is the
  envelope (one on `Shoot_Synth` was removed because it silenced held notes).
- `Impact_Synth`'s voice never ends on its own; `SynthAudio.PlayImpact` stops it explicitly.
- `Kick_Impact` is excluded from the banks (Inclusion = False).
- Edit `.wwu` files only with Wwise Authoring closed. Regenerate banks with:
  `"/Applications/Audiokinetic/Wwise 2023.1.4.8496/Wwise.app/Contents/Tools/WwiseConsole.sh" generate-soundbank WwiseSynthTest_WwiseProject/WwiseSynthTest_WwiseProject.wproj --platform Mac Windows`
  and commit the regenerated `GeneratedSoundBanks/`.

## Conventions

- New code: braces on the same line, `[SerializeField]` private fields (no `private`
  keyword), a short `//` header comment on each class saying what it is and why, sparse
  inline comments. Match the legacy style only when editing legacy files.
- Balance numbers go in `SynthTuning` (weapon) or the scene builders (enemies/rooms), not
  scattered constants. Enemy HP is balanced against ~45 DPS per default weapon.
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
