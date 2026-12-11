using UnityEngine;

// What the modulators listen to this frame
public struct ModInputs
{
    public bool gate;          // the note key (LMB) is held
    public bool noteStarted;   // the envelope started a new note this frame
    public bool wheel;         // the Mod Wheel key (RMB) is held
    public float noteAttack;   // the note's attack time (drift key sync aims its peak there)
}

// Moves knobs every frame, in notches. In order:
//  1. a drifting synth's built-in LFO sweeps its knob over its window and a notch past each end;
//  2. the rack's modulators, left to right: an LFO sweeps the next device's knob back and forth
//     around its set notch, an Envelope pushes it toward the top of its window while the note
//     plays (bottom if inverted). Rarer modulators reach past the window (modReachByRarity).
//     A modulator in front of another modulates it before it runs. A patch cable adds the
//     device after the target as a second target. Under the Signal Stages rules a modulator in
//     the last slot wraps to the first device after the synth, and the rack's Envelopes are left
//     to StageProgram (it reads them per signal);
//  3. the Mod Wheel's modulator, gated by RMB instead of the note.
// Live positions snap to whole notches unless Quantize is off (dev).
public class RackModulator
{
    public static bool Quantize = true;

    readonly RackLayout layout;
    readonly SynthPatch patch;
    readonly SynthTuning tuning;
    readonly float[] phases;
    readonly EnvelopeFollower[] envelopes;
    readonly EnvelopeFollower wheelEnvelope = new EnvelopeFollower();
    float wheelPhase;
    bool wheelWasHeld;
    float driftPhase;
    readonly bool driftSynced;

    public RackModulator(RackLayout layout, SynthPatch patch, SynthTuning tuning) {
        this.layout = layout;
        this.patch = patch;
        this.tuning = tuning;
        phases = new float[layout.devices.Count];
        envelopes = new EnvelopeFollower[layout.devices.Count];
        for (int i = 0; i < envelopes.Length; i++)
            envelopes[i] = new EnvelopeFollower();
        driftSynced = Drift != null && (Drift.keySync || EnvelopeDrivesSynthKnob(Drift.knob));
    }

    SynthDrift Drift => patch.synth != null && patch.synth.drift != null && patch.synth.drift.on ? patch.synth.drift : null;

    public bool Active {
        get {
            if (Drift != null || layout.WheelTarget(patch, out _) != null)
                return true;
            foreach (var device in layout.devices) {
                if (device.IsModulator && layout.ModTarget(device) != null)
                    return true;
            }
            return false;
        }
    }

    public bool DriftSynced => driftSynced;
    public float Phase(int device) => device >= 0 && device < phases.Length ? phases[device] : 0f;
    public float EnvelopeLevel(int device) => device >= 0 && device < envelopes.Length ? envelopes[device].Level : 0f;
    public float WheelLevel => layout.Wheel == null ? 0f
        : layout.Wheel.IsEnvelope ? wheelEnvelope.Level : (wheelWasHeld ? Mathf.Abs(Wave(patch.wheel.wave, wheelPhase)) : 0f);
    public bool WheelHeld => wheelWasHeld;

    public void Tick(float dt, ModInputs input) {
        layout.ResetLive();

        // 1. Drift
        SynthDrift drift = Drift;
        DeviceSlot synth = layout.Synth;
        if (drift != null && synth != null) {
            if (driftSynced && input.noteStarted)
                driftPhase = Mathf.Repeat(PeakPhase(drift.wave) - drift.rate * input.noteAttack, 1f);
            else
                driftPhase = Mathf.Repeat(driftPhase + drift.rate * dt, 1f);
            int knob = synth.IndexOf(drift.knob);
            if (knob >= 0)
                Drive(synth, knob, Wave(drift.wave, driftPhase), true, false, tuning.driftReach, 1f);
        }

        // 2. The rack's modulators, left to right
        foreach (var mod in layout.devices) {
            if (!mod.IsModulator || (layout.StageRules && mod.IsEnvelope))
                continue;
            float amount = Advance(mod, dt, input.gate, input.noteStarted, ref phases[mod.device], envelopes[mod.device]);
            DeviceSlot driven = layout.ModTarget(mod);
            ApplyTo(mod, driven, amount);
            if (mod.module.cable && driven != null)
                ApplyTo(mod, layout.Next(driven), amount);
        }

        // 3. The Mod Wheel, on RMB
        DeviceSlot wheel = layout.Wheel;
        DeviceSlot target = layout.WheelTarget(patch, out int wheelKnob);
        if (wheel != null) {
            bool pressed = input.wheel && !wheelWasHeld;
            float amount;
            if (wheel.IsEnvelope) {
                amount = Advance(wheel, dt, input.wheel, pressed, ref wheelPhase, wheelEnvelope);
            }
            else {
                if (pressed)
                    wheelPhase = 0f;
                amount = input.wheel ? Advance(wheel, dt, true, false, ref wheelPhase, wheelEnvelope) : 0f;
            }
            wheelWasHeld = input.wheel;
            if (target != null && wheelKnob >= 0 && (input.wheel || wheel.IsEnvelope))
                Drive(target, wheelKnob, amount, !wheel.IsEnvelope, wheel.module.invert, Reach(wheel), wheel.Param(KnobIds.Depth, 1f));
        }
    }

    // Steps a modulator's clock and returns its output: -1..1 for an LFO, 0..1 for an Envelope
    float Advance(DeviceSlot mod, float dt, bool gate, bool retrigger, ref float phase, EnvelopeFollower envelope) {
        if (mod.IsEnvelope) {
            envelope.Tick(dt, gate, retrigger,
                          mod.Param(KnobIds.EnvAttack, 0.05f), mod.Param(KnobIds.EnvDecay, 0.3f),
                          mod.Param(KnobIds.EnvSustain, 0.5f), mod.Param(KnobIds.EnvRelease, 0.2f));
            return envelope.Level;
        }
        phase = Mathf.Repeat(phase + mod.Param(KnobIds.Rate, 1f) * dt, 1f);
        return Wave(mod.module.wave, phase);
    }

    void ApplyTo(DeviceSlot mod, DeviceSlot target, float amount) {
        if (target == null)
            return;
        int knob = target.TargetKnob(mod.module.lfoTarget);
        if (knob < 0 || target.defs[knob].fullRange && !target.isSynth)
            return;
        Drive(target, knob, amount, !mod.IsEnvelope, mod.module.invert, Reach(mod), mod.Param(KnobIds.Depth, 1f));
    }

    int Reach(DeviceSlot mod) => tuning.ModReach(mod.rarity);

    // Which knob of `target` a modulator moves (-1 if none)
    public static int TargetKnob(DeviceSlot modulator, DeviceSlot target) {
        if (target == null || modulator == null || modulator.module == null)
            return -1;
        return target.TargetKnob(modulator.module.lfoTarget);
    }

    // Moves a knob's live notch. Bipolar (LFO, drift): ±amount of half the window plus the reach,
    // around where it is now. Unipolar (Envelope): amount of the way to the window's edge (+ reach).
    static void Drive(DeviceSlot target, int knob, float amount, bool bipolar, bool invert, int reach, float depth) {
        Vector2Int w = target.Window(knob);
        int count = target.NotchCount(knob);
        float lo = Mathf.Max(0f, w.x - reach);
        float hi = Mathf.Min(count - 1f, w.y + reach);
        float current = target.liveNotch[knob];
        float next;
        if (bipolar) {
            next = current + amount * depth * ((w.y - w.x) * 0.5f + reach);
        }
        else {
            float edge = invert ? lo : hi;
            next = current + amount * depth * (edge - current);
        }
        next = Mathf.Clamp(next, lo, hi);
        if (Quantize)
            next = Mathf.Round(next);
        target.SetLiveNotch(knob, next);
    }

    bool EnvelopeDrivesSynthKnob(string knobId) {
        if (string.IsNullOrEmpty(knobId))
            return false;
        foreach (var device in layout.devices) {
            if (device.IsEnvelope && layout.ModTarget(device) == layout.Synth && layout.Synth != null
                && layout.Synth.TargetKnob(device.module.lfoTarget) == layout.Synth.IndexOf(knobId))
                return true;
        }
        return layout.Wheel != null && layout.Wheel.IsEnvelope && patch.synth.wheelKnob == knobId;
    }

    // Phase at which each wave peaks
    static float PeakPhase(int wave) {
        switch (wave) {
            case 1:  return 0.5f;
            case 2:  return 0f;
            case 3:  return 0.999f;
            default: return 0.25f;
        }
    }

    // -1..1
    public static float Wave(int wave, float phase) {
        switch (wave) {
            case 1:  return 1f - 4f * Mathf.Abs(phase - 0.5f);           // triangle, peak mid-cycle
            case 2:  return phase < 0.5f ? 1f : -1f;                      // square
            case 3:  return 2f * phase - 1f;                              // saw up
            default: return Mathf.Sin(phase * 2f * Mathf.PI);             // sine
        }
    }
}

// A small ADSR that follows a key, for Envelope modulators (0..1)
public class EnvelopeFollower
{
    enum Stage { Idle, Attack, Decay, Sustain, Release }

    Stage stage;
    bool held;

    public float Level { get; private set; }
    public bool Idle => stage == Stage.Idle;

    public void Tick(float dt, bool gate, bool retrigger, float attack, float decay, float sustain, float release) {
        if (retrigger || (gate && !held))
            stage = Stage.Attack;
        else if (!gate && held && stage != Stage.Idle)
            stage = Stage.Release;
        held = gate;
        sustain = Mathf.Clamp01(sustain);

        switch (stage) {
            case Stage.Attack:
                Level += dt / Mathf.Max(attack, 0.001f);
                if (Level >= 1f) {
                    Level = 1f;
                    stage = Stage.Decay;
                }
                break;
            case Stage.Decay:
                Level -= dt / Mathf.Max(decay, 0.001f) * (1f - sustain);
                if (Level <= sustain) {
                    Level = sustain;
                    stage = Stage.Sustain;
                }
                break;
            case Stage.Sustain:
                Level = sustain;
                if (!gate)
                    stage = Stage.Release;
                break;
            case Stage.Release:
                Level -= dt / Mathf.Max(release, 0.001f);
                if (Level <= 0f) {
                    Level = 0f;
                    stage = Stage.Idle;
                }
                break;
        }
    }
}
