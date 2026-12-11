# Making the synth approachable

Design notes from the November 2026 discussion, and what the `feature/approachable-synth` draft
implements. The goal: a player with no synth or DAW experience can enjoy the weapon and finish a
run without touching a knob. A player who knows synths finds the sounds and the chain order behave
the way they expect, and the depth is in learning how that order plays out in a fight.

Status: **draft**. The numbers are first guesses for balancing. Anything still marked "decide"
below has a dev toggle (F1) so it can be tried in game before deciding.

---

## Principles

1. **Choices first, knobs second.** The main decisions are which modules you carry, **their order
   in the chain** (the main skill), and which synth you play. Knob settings are optional
   fine-tuning, and leaving them alone is never a trap.
2. **Every knob is a trade-off.** A knob slides between two good things, so no setting is simply
   worse. That makes random rolls exciting instead of frustrating, makes upgrading in either
   direction meaningful, and makes sweeping a knob with a modulator a change of playstyle rather
   than a strength bar.
3. **Real names, with a combat subtitle.** Modules keep their audio names (Delay, Chorus, ...) so
   synth players feel at home and everyone else learns the real terms. Each also carries a short
   line saying what it does in a fight.
4. **No editing during combat.** The rack is edited at workbenches. Picking a part up mid-run
   offers a quick **hotswap** instead. The in-combat skill comes from the character's Mod Wheel
   (RMB), not from menus.
5. **Keep the music free.** Gameplay doesn't sync to the music's tempo. Rhythm and pitch are left
   for future characters (drums, acoustic).

## Knobs: 9 notches, a window of 5

- Every knob has **9 notches** (`SynthTuning.knobNotches`). By default the knob's default value
  is the middle notch and the notches are spaced evenly on each side. A knob can list its own
  values instead: detune walks up the roughness curve (`0 3 6 12 18 28 40 60 90` cents, where
  every other notch is a named `DetuneNotch`), and octave is whole steps.
- A copy of a module or synth exposes a **window of 5 notches** (`windowNotches`), rolled when it
  drops. You can set the knob anywhere inside the window, but only at a workbench.
- **Widening:** at a workbench, one spare part widens a window by a notch on the side you choose,
  up to **7** (`maxWindowNotches`). Pushing toward one end commits you further to that playstyle.
- **Modulators move knobs** in whole notches (smooth modulation is a dev toggle). Rarer
  modulators **reach a notch past the target's window** (`modReachByRarity`: Epic and Legendary
  reach 1). **Drift** visits a notch past each end too. In short, upgrades let you *live* closer to
  an extreme, and modulators and drift let you *visit* past it.

## One trade-off knob per module

Each module has a single knob. It is a macro: moving it moves the module's hidden parameters
between their low-end and high-end values (`ModuleDef.parameters`). The Wwise rack RTPCs still
receive the same parameters in the same order, so the audio side didn't change.

| Module | Subtitle | Knob: low end ↔ high end | Hidden parameters (low → high) |
|---|---|---|---|
| Delay | Echo: repeats each note | **Echoes**: 1 strong echo ↔ many faint echoes | repeats 1→5, mix 0.9→0.4, feedback 0→0.7, time 0.18 s |
| Distortion | Grit: harsher, hits harder up close | **Grit**: a slight edge, full reach ↔ huge hits, short reach | drive 1.5→6, mix 0.6→1, reach ×1→×0.7 |
| Filter | Calm: softer tone, longer reach, more crits | **Calm**: open, keeps the bite ↔ closed, calm, long reach | cutoff 1→0.1, resonance (crit) 0.8→0.2, reach ×1→×1.25 |
| Chorus | Spread: splits into a fan | **Spread**: tight, focused fan ↔ wide spray of weak voices | voices 2→4, spread 5°→28°, mix 0.7→0.45 |
| Compressor | Steady: weak hits come up | **Squash**: light touch ↔ every hit the same | pulls each hit 30%→95% of the way to level 0.8 |
| Reverb | Linger: leaves a damaging pool | **Linger**: strong hits, small pool ↔ weak hits, big lasting pool | mix 0.1→0.6, size 1.2→3.2 m |
| LFO | Wobble: keeps moving one knob | **Rate**: slow, wide sweep ↔ fast flutter | rate 0.125→2 Hz, depth 1→0.6 (wave fixed per drop) |
| Envelope | Follow: moves a knob with your note | **Shape**: snap (jumps at the note's start) ↔ swell (builds while you hold) | attack 0.02→1.2 s, sustain 0→1, release 0.1→0.3 s |

**Rarity** makes hidden parameters a little stronger (`ParamDef.perRarity`: for example a Rare
Delay's echoes are 6% louder and an Epic Reverb's pool 12% bigger), and it gives modulators their
reach. Merging two copies of the same module at the same rarity makes one copy a rarity up.

Changed behaviour: the **Compressor** now pulls every hit toward one level, so big single shots
come down a little. It used to only raise quiet hits, which made it strictly better.

## Modulators

Both modulator types act on **the device after them** (the synth picks which of its knobs).
- **LFO**: always running, back and forth around the set notch.
- **Envelope** (new): follows your note. It pushes the knob toward the top of its window while the
  note plays (or the bottom, if inverted at a workbench). On Pluck it restarts on every note; on
  Swell it follows your charge.
- **Patch cable** (boss reward): the modulator also drives the device after its target.
- A modulator in front of another modulator modulates it first, so you can chain them.

**Sidechain is parked.** Making its source depend on where it sits in the chain felt unclear.
If it comes back, it will be as an LFO trait built on existing signals, e.g. an LFO whose cycle
restarts whenever one of your notes hits an enemy. Triggers from outside the chain (dashing,
taking damage) are better as passive items.

## The Mod Wheel (default character)

A performance slot outside the rack, played with **RMB**. It replaces the old Vibrato special.
- It starts with a Common **LFO aimed at the synth's Detune**. Hold RMB and the tone wobbles
  harsher; let go and the knob drops back at once.
- Found LFOs and Envelopes can be put in it at a workbench. **A modulator answers to whichever key
  drives its slot**: in the rack, the note (LMB); in the Mod Wheel, RMB. An LFO there runs only
  while RMB is held (phase restarts on each press). An Envelope there plays on RMB: attack on press,
  sustain while held, release after letting go, so the ramp comes from the envelope's shape.
- **Aim** (which knob it moves) is a workbench choice: any knob in the chain. The aim is stored on
  the target device, so it follows that device when the rack is reordered.

## Synths are pickups

- A synth is a part (`SynthUnit`) with its own shape, oscillators and rolled knob windows. You can
  find one, keep up to 2 spares in the case, and swap at a workbench (or hotswap it on pickup).
- **Drift** (old analog synths; 30% of found synths, `synthDriftChance`): a built-in LFO on one
  synth knob that sweeps the window **plus a notch past each end**. Strong but inconsistent.
  - **Counterplay:** if an Envelope also drives that knob (in the rack before the synth, or in the
    Mod Wheel), the drift **restarts on every note, timed so its peak lands as the note's attack
    ends**, i.e. on a Pluck burst or a fully charged Swell. Dev toggle: force key sync.
- **Decide:** whether found synths keep your run's shape. For now they roll any shape (dev
  toggle: keep shape).

## Workbenches, hotswaps and the case

- **Workbench rooms:** in a run, a workbench appears in every room without waves (the lobby, and
  safe zones like Stilt Row), with a training dummy next to it. Standing at it opens the rack for
  **free editing**:
  - reorder modules and move them to and from the case
  - set notches, and widen windows with spare parts
  - merge duplicates (drop one onto a matching module)
  - salvage parts in the salvage bin (1 spare part, +1 per rarity tier)
  - fill and aim the Mod Wheel, and invert Envelopes
  - swap synths

  Leaving the bench locks the rack again. The ADSR demo counts as a **practice room**: everything
  is editable there.
- **Hotswap:** walk onto a part lying on the ground. **E** stashes it in the case. **1–9** put it
  straight into the rack, either into a free slot at any position or in place of a module (which
  goes to the case). Every option shows the chain it produces and its estimated DPS, so the order
  is the visible choice. A synth can be stashed or played at once. Anything the case can't hold
  stays on the ground.
- **Room rewards** (draft): clearing a combat room drops one part between you and the exit: a
  random module (rarity weights 60/28/10/2%) or, 25% of the time, a synth.
- **The case:** 8 module slots, 2 spare synths, and a count of spare parts.

## Boss rewards (all in the dev panel for now)

Every reward should help nearly any build, so no one has to hope for a particular boss.
- **+1 rack slot** (3 → 4). The 4th effect has no Wwise bus yet, so it is silent but works in play.
- **Patch cable** on a modulator.
- **Sub-oscillator:** a weaker (35%), fatter, slower, shorter-range shot under every note. Only
  the **first effect** in the chain touches it, and it doesn't keep streaming through a held
  note's release. Building around slot 1 is a real choice.

## Combat HUD

The rack strip collapses in a fight to chips in chain order. They pulse when their device touches
a note (Delay on echoes, Chorus on split voices, Reverb on pooled hits) and show the knob's notch
moving. The Mod Wheel chip lights while RMB is held. In a run, the full rack opens by itself at a
workbench.

---

## What's in the draft branch

| Piece | Where |
|---|---|
| Notches, windows, widening | `Model/Rack/Knob.cs`, `SynthTuning` (Knobs section) |
| Trade-off knobs, hidden parameters, subtitles, Envelope module | `Model/Rack/ModuleDef.cs` |
| Live notches, parameter lookup, Mod Wheel target | `Model/Rack/RackLayout.cs` |
| LFO / Envelope / drift / Mod Wheel / patch cable | `Model/Rack/RackModulator.cs` (+ `EnvelopeFollower`) |
| Effects on the new parameters | `Model/Rack/RackEffects.cs` |
| Synth pickups, drift | `Model/Rack/SynthUnit.cs`, `SynthKnobs.cs` (`SynthDevice`, `SynthDrift`) |
| Hotswap rules | `Model/Rack/Hotswap.cs` |
| Case: spare synths, parts, merge, salvage | `Model/Rack/ModuleInventory.cs` |
| Mod Wheel aim | `Model/ModWheel.cs` (was `ModTarget.cs`) |
| Sub-oscillator | `SignalChain.ProcessFirst`, `DpsEstimator.SubHit`, `EnvelopeWeapon` |
| Workbench, pickups, room rewards, edit rules | `Game/Workshop/` (`Workbench`, `PartPickup`, `RunWorkshop`, `RackRules`) |
| Hotswap prompt, rack HUD | `Demo/HotswapPrompt.cs`, `Demo/RackHUD.cs` |
| Tests | `Tests/EditMode/RackTests.cs`, `SignalChainTests.cs` (+ updated stats/trace tests), PlayMode Mod Wheel and sub-osc tests |

The workbenches and rewards are built at runtime (`RunManager` adds `RunWorkshop`), so no scene
needed rebuilding. `SynthTuning.asset` was regenerated with `SynthTuningDefaults`.

### Dev panel (F1)
- spawn any module (including Envelope) or a synth (optionally drifting), into the case or onto
  the ground to try hotswaps
- found synths keep my shape; reward drops on/off
- edit anywhere; free widening; change shape and waveforms by hand; place a bench here;
  +3 spare parts
- every notch open; smooth modulation; drift key sync
- sub-oscillator; rack slots 3/4; patch cable on each modulator
- the music player

## Still to decide

1. **Rarity:** is "slightly stronger parameters + modulator reach" enough? Other options are
   reach only, or a second assignable target for modulators.
2. **Found synths and shape:** keep the run's shape, or roll any shape (current)?
3. **Rewards:** one part per room (current), or a choice of 2–3 like Hades' boons?
4. **Spare parts:** salvage only (current), or also a room reward?
5. **Mod Wheel default aim:** Detune (current) or something more visible, such as Chorus spread
   when one is equipped?
6. **Health bars** and the harsh/pure damage art: later, after playtesting.

## Related drafts (private claude.ai artifacts)
- Tutorial outlines (three routes, the guide, the camp's residents): https://claude.ai/artifact/9WHpvoE6kdA4HBRWXnKDKi
- Room varieties (15 room drafts, district stitching): https://claude.ai/artifact/9EFUUryznmS8zciEztftJE
- Rack Build Explorer (DPS of every chain, retunable): https://claude.ai/artifact/FEZMnoNTeC7c8tCK6NXRZB.
  Its JavaScript model was checked against this branch's `DpsEstimator` on 120 random builds (largest
  difference 0.001%). Re-port it if `RackEffects`, `PatchStats` or `EnvelopeRunner` change.
